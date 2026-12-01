using System;
using System.Collections.Generic;
using System.Threading;
using TimeVault.Core.DataStructures;
using TimeVault.Core.Models;
using TimeVault.Core.Services.Backup;
using TimeVault.Core.Services.VersionControl;

namespace TimeVault.Core.Services.Scheduler
{
    // Keeps a priority queue of backup jobs, runs due jobs via BackupService,
    // and regularly tells VersionService to process pending file-change events.
    public class SchedulerService
    {
        // Service used to run each backup job against its watched folder.
        private readonly BackupService _backupService;

        // Service used to process queued file-change events on every tick.
        private readonly VersionService _versionService;

        // Priority queue that keeps the job with the earliest NextRunAt on top.
        private readonly MinHeap _heap;

        // Official dictionary of active jobs by job.Id (case-insensitive).
        private readonly Dictionary<string, BackupJob> _jobsById;

        // Registered watched folders by folder.Id (case-insensitive).
        private readonly Dictionary<string, WatchedFolder> _foldersById;

        // Protects _heap, _jobsById, _foldersById, and _timer across threads.
        private readonly object _lock = new object();

        // Background timer that triggers Tick regularly; null when stopped.
        private Timer? _timer;

        // Flag (0 = idle, 1 = running) used with Interlocked to stop overlapping Tick calls.
        private int _isTicking;

        // True when the background timer is running, false when stopped.
        public bool IsRunning
        {
            get
            {
                lock (_lock)
                {
                    return _timer != null;
                }
            }
        }

        // Creates a SchedulerService with the required backup and version services.
        public SchedulerService(BackupService backupService, VersionService versionService)
        {
            if (backupService == null)
            {
                throw new ArgumentNullException(nameof(backupService));
            }

            if (versionService == null)
            {
                throw new ArgumentNullException(nameof(versionService));
            }

            _backupService = backupService;
            _versionService = versionService;
            _heap = new MinHeap();
            _jobsById = new Dictionary<string, BackupJob>(StringComparer.OrdinalIgnoreCase);
            _foldersById = new Dictionary<string, WatchedFolder>(StringComparer.OrdinalIgnoreCase);
        }

        // Registers (or replaces) a watched folder so backup jobs can reference it by Id.
        public void RegisterFolder(WatchedFolder folder)
        {
            if (folder == null)
            {
                throw new ArgumentNullException(nameof(folder));
            }

            if (string.IsNullOrWhiteSpace(folder.Id))
            {
                throw new ArgumentException("Folder Id cannot be empty.", nameof(folder));
            }

            if (string.IsNullOrWhiteSpace(folder.Path))
            {
                throw new ArgumentException("Folder Path cannot be empty.", nameof(folder));
            }

            lock (_lock)
            {
                _foldersById[folder.Id] = folder;
            }
        }

        // Validates and adds a backup job to the official job list and the priority heap.
        public void AddJob(BackupJob job)
        {
            ValidateNewJob(job);

            lock (_lock)
            {
                if (!_foldersById.ContainsKey(job.WatchedFolderId!))
                {
                    throw new ArgumentException("Watched folder is not registered: " + job.WatchedFolderId, nameof(job));
                }

                if (_jobsById.ContainsKey(job.Id!))
                {
                    throw new ArgumentException("A job with this Id already exists. Use RemoveJob first.", nameof(job));
                }

                if (job.NextRunAt == default(DateTime))
                {
                    job.NextRunAt = CalculateNextRun(job.Schedule, DateTime.Now);
                }

                _jobsById[job.Id!] = job;
                _heap.Add(job);
            }
        }

        // Removes a job from the official list using lazy deletion (stays in _heap until popped and dropped).
        public bool RemoveJob(string jobId)
        {
            if (string.IsNullOrWhiteSpace(jobId))
            {
                return false;
            }

            // We remove from _jobsById only because MinHeap cannot remove an item from the middle.
            // When Tick pops the stale entry later, it sees it is no longer registered and drops it.
            lock (_lock)
            {
                return _jobsById.Remove(jobId);
            }
        }

        // Enables or disables a job; disabled jobs stay in the heap so re-enabling works cleanly.
        public bool SetJobEnabled(string jobId, bool enabled)
        {
            if (string.IsNullOrWhiteSpace(jobId))
            {
                return false;
            }

            lock (_lock)
            {
                if (!_jobsById.TryGetValue(jobId, out BackupJob? job))
                {
                    return false;
                }

                job.IsEnabled = enabled;
                return true;
            }
        }

        // Returns a new list copy of all registered jobs so callers cannot mutate internal state.
        public List<BackupJob> GetJobs()
        {
            List<BackupJob> jobsCopy = new List<BackupJob>();

            lock (_lock)
            {
                foreach (BackupJob job in _jobsById.Values)
                {
                    jobsCopy.Add(job);
                }
            }

            return jobsCopy;
        }

        // Returns the NextRunAt of the heap's top job, or null if the heap is empty.
        public DateTime? GetNextDueTime()
        {
            lock (_lock)
            {
                if (_heap.IsEmpty)
                {
                    return null;
                }

                BackupJob? topJob = _heap.Peek();
                if (topJob == null)
                {
                    return null;
                }

                return topJob.NextRunAt;
            }
        }

        // Processes pending file changes and runs all due jobs at or before `now`; returns executed job count.
        public int Tick(DateTime now)
        {
            if (Interlocked.CompareExchange(ref _isTicking, 1, 0) != 0)
            {
                return 0;
            }

            int executedCount = 0;

            try
            {
                ProcessFileChangesSafely();

                while (TryTakeDueJob(now, out BackupJob? dueJob))
                {
                    if (dueJob == null || !IsJobStillRegistered(dueJob))
                    {
                        continue;
                    }

                    if (dueJob.IsEnabled && RunJob(dueJob))
                    {
                        executedCount++;
                    }

                    RescheduleJob(dueJob, now);
                }
            }
            finally
            {
                Interlocked.Exchange(ref _isTicking, 0);
            }

            return executedCount;
        }

        // Starts the background timer to call Tick every intervalSeconds; does nothing if already running.
        public void Start(int intervalSeconds = 1)
        {
            if (intervalSeconds < 1)
            {
                throw new ArgumentException("Interval must be at least 1 second.", nameof(intervalSeconds));
            }

            lock (_lock)
            {
                if (_timer != null)
                {
                    return;
                }

                TimeSpan interval = TimeSpan.FromSeconds(intervalSeconds);
                _timer = new Timer(OnTimerElapsed, null, interval, interval);
            }
        }

        // Stops and disposes the background timer; safe to call multiple times.
        public void Stop()
        {
            Timer? timerToDispose;

            lock (_lock)
            {
                if (_timer == null)
                {
                    return;
                }

                timerToDispose = _timer;
                _timer = null;
            }

            timerToDispose.Dispose();
        }

        // Timer callback that runs Tick safely so background exceptions never crash the application.
        private void OnTimerElapsed(object? state)
        {
            try
            {
                Tick(DateTime.Now);
            }
            catch (Exception)
            {
                // Keep timer errors from crashing the background thread.
            }
        }

        // Validates basic fields and schedule format of a BackupJob before adding it.
        private void ValidateNewJob(BackupJob job)
        {
            if (job == null)
            {
                throw new ArgumentNullException(nameof(job));
            }

            if (string.IsNullOrWhiteSpace(job.Id))
            {
                throw new ArgumentException("Job Id cannot be empty.", nameof(job));
            }

            if (string.IsNullOrWhiteSpace(job.WatchedFolderId))
            {
                throw new ArgumentException("WatchedFolderId cannot be empty.", nameof(job));
            }

            if (!IsScheduleValid(job.Schedule))
            {
                throw new ArgumentException("Invalid schedule: " + job.Schedule, nameof(job));
            }
        }

        // Runs VersionService.ProcessPendingEvents inside try/catch so errors never block scheduled backups.
        private void ProcessFileChangesSafely()
        {
            try
            {
                _versionService.ProcessPendingEvents();
            }
            catch (Exception)
            {
                // Ignore event processing errors here so backup jobs still run on schedule.
            }
        }

        // Pops and returns the earliest job if its NextRunAt is at or before `now`; otherwise returns false.
        private bool TryTakeDueJob(DateTime now, out BackupJob? dueJob)
        {
            lock (_lock)
            {
                if (_heap.IsEmpty)
                {
                    dueJob = null;
                    return false;
                }

                BackupJob? topJob = _heap.Peek();
                if (topJob == null || topJob.NextRunAt > now)
                {
                    dueJob = null;
                    return false;
                }

                dueJob = _heap.RemoveMin();
                return dueJob != null;
            }
        }

        // Checks whether a popped job is still the active job registered under its Id (filters lazy-deleted jobs).
        private bool IsJobStillRegistered(BackupJob job)
        {
            if (string.IsNullOrWhiteSpace(job.Id))
            {
                return false;
            }

            lock (_lock)
            {
                if (!_jobsById.TryGetValue(job.Id, out BackupJob? registeredJob))
                {
                    return false;
                }

                return object.ReferenceEquals(registeredJob, job);
            }
        }

        // Looks up the job's folder under lock and runs BackupService.ExecuteJob outside the lock; returns true if executed.
        private bool RunJob(BackupJob dueJob)
        {
            WatchedFolder? folder = FindRegisteredFolder(dueJob.WatchedFolderId);
            if (folder == null)
            {
                dueJob.LastError = "Watched folder is not registered.";
                return false;
            }

            try
            {
                _backupService.ExecuteJob(dueJob, folder);
                return true;
            }
            catch (Exception ex)
            {
                dueJob.LastError = ex.Message;
                return true;
            }
        }

        // Looks up a registered folder by Id in a thread-safe way.
        private WatchedFolder? FindRegisteredFolder(string? folderId)
        {
            if (string.IsNullOrWhiteSpace(folderId))
            {
                return null;
            }

            lock (_lock)
            {
                if (_foldersById.TryGetValue(folderId, out WatchedFolder? folder))
                {
                    return folder;
                }
            }

            return null;
        }

        // Updates NextRunAt AFTER the job was removed from _heap, then adds it back if still registered.
        private void RescheduleJob(BackupJob job, DateTime now)
        {
            DateTime nextRun;

            try
            {
                nextRun = CalculateNextRun(job.Schedule, now);
            }
            catch (Exception ex)
            {
                // Push invalid schedules 1 hour ahead so the job cannot spin in an infinite loop.
                job.LastError = ex.Message;
                nextRun = now.AddHours(1);
            }

            // IMPORTANT: NextRunAt must only be modified AFTER the job has been removed from _heap.
            // Changing NextRunAt while the job is still inside the heap would break the heap ordering.
            job.NextRunAt = nextRun;

            lock (_lock)
            {
                if (!string.IsNullOrWhiteSpace(job.Id) &&
                    _jobsById.TryGetValue(job.Id, out BackupJob? registeredJob) &&
                    object.ReferenceEquals(registeredJob, job))
                {
                    _heap.Add(job);
                }
            }
        }

        // Returns true if the schedule string parses cleanly, or false if it is invalid.
        private bool IsScheduleValid(string? schedule)
        {
            try
            {
                CalculateNextRun(schedule, DateTime.Now);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        // Calculates the next run time strictly after `after` for the 3 supported formats:
        //   1) "daily"      (example: "daily" -> 1 day after `after`)
        //   2) "weekly"     (example: "weekly" -> 7 days after `after`)
        //   3) "m h * * *"  (example: "0 2 * * *" -> next 2:00 AM after `after`)
        private DateTime CalculateNextRun(string? schedule, DateTime after)
        {
            if (string.IsNullOrWhiteSpace(schedule))
            {
                throw new ArgumentException("Unsupported schedule: " + schedule);
            }

            string normalized = schedule.Trim().ToLower();

            if (normalized == "daily")
            {
                return after.AddDays(1);
            }

            if (normalized == "weekly")
            {
                return after.AddDays(7);
            }

            return CalculateDailyCronNextRun(normalized, schedule, after);
        }

        // Parses "m h * * *" and returns the next occurrence of hour:minute strictly after `after`.
        private DateTime CalculateDailyCronNextRun(string normalizedSchedule, string originalSchedule, DateTime after)
        {
            string[] parts = normalizedSchedule.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 5 || parts[2] != "*" || parts[3] != "*" || parts[4] != "*")
            {
                throw new ArgumentException("Unsupported schedule: " + originalSchedule);
            }

            if (!int.TryParse(parts[0], out int minute) || !int.TryParse(parts[1], out int hour))
            {
                throw new ArgumentException("Unsupported schedule: " + originalSchedule);
            }

            if (minute < 0 || minute > 59 || hour < 0 || hour > 23)
            {
                throw new ArgumentException("Unsupported schedule: " + originalSchedule);
            }

            DateTime candidate = after.Date.AddHours(hour).AddMinutes(minute);
            if (candidate <= after)
            {
                candidate = candidate.AddDays(1);
            }

            return candidate;
        }
    }
}