using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using TimeVault.Core.DataStructures;
using TimeVault.Core.Models;
using TimeVault.Core.Services.Backup;
using TimeVault.Core.Services.Compare;
using TimeVault.Core.Services.Hashing;
using TimeVault.Core.Services.Scheduler;
using TimeVault.Core.Services.VersionControl;
using TimeVault.Core.Services.Watcher;

namespace TimeVault.App
{
    public partial class Form1 : Form
    {
        // Core services
        private readonly HashService _hashService = new();
        private readonly VersionService _versionService;
        private readonly BackupService _backupService;
        private readonly CompareService _compareService;
        private readonly LinkedQueue _eventQueue = new();
        private readonly WatcherService _watcherService;
        private readonly SchedulerService _schedulerService;

        // Storage paths
        private readonly string _storageRoot;
        private readonly string _configPath;

        // UI Controls
        private TabControl _tabControl = null!;
        private ListView _lvFolders = null!;
        private ListView _lvJobs = null!;
        private ListView _lvVersions = null!;
        private ListView _lvSnapshots = null!;
        private ListView _lvChanges = null!;
        private Button _btnAddFolder = null!;
        private Button _btnRemoveFolder = null!;
        private Button _btnBackupNow = null!;
        private Button _btnCreateSnapshot = null!;
        private Button _btnAddJob = null!;
        private Button _btnEditJob = null!;
        private Button _btnDeleteJob = null!;
        private Button _btnToggleJob = null!;
        private Button _btnRestoreVersion = null!;
        private Button _btnCompareVersion = null!;
        private Button _btnOpenVersionFolder = null!;
        private Button _btnRestoreSnapshot = null!;
        private Button _btnCompareSnapshot = null!;
        private Label _lblStatus = null!;
        private System.Windows.Forms.Timer _changeTimer = null!;
        private System.Windows.Forms.Timer _statusTimer = null!;

        // UI state
        private WatchedFolder? _selectedFolder;
        private BackupJob? _selectedJob;
        private FileVersion? _selectedVersion;
        private Snapshot? _selectedSnapshot;
        private readonly List<ChangeEvent> _pendingChanges = new();
        private readonly List<Snapshot> _snapshots = new();

        public Form1()
        {
            // Initialize storage paths
            _storageRoot = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TimeVault", "Storage");
            _configPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TimeVault", "config.json");

            Directory.CreateDirectory(_storageRoot);

            // Initialize services
            _versionService = new VersionService(_hashService, _storageRoot);
            _backupService = new BackupService(_versionService);
            _compareService = new CompareService(_versionService, _hashService);
            _watcherService = new WatcherService(_eventQueue);
            _schedulerService = new SchedulerService(_backupService, _watcherService);

            // Wire scheduler events
            _schedulerService.JobCompleted += OnJobCompleted;
            _schedulerService.NextJobChanged += OnNextJobChanged;

            InitializeComponent();
            LoadConfig();
            SetupUI();
            _schedulerService.Start();
        }

        private void InitializeComponent()
        {
            Text = "TimeVault - File Versioning & Backup";
            MinimumSize = new Size(1000, 650);
            StartPosition = FormStartPosition.CenterScreen;

            // Main layout
            var mainLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(10)
            };
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            mainLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            Controls.Add(mainLayout);

            // Tab control
            _tabControl = new TabControl { Dock = DockStyle.Fill };
            mainLayout.Controls.Add(_tabControl, 0, 0);

            // Tab 1: Folders
            var tabFolders = new TabPage("Folders");
            _tabControl.TabPages.Add(tabFolders);
            SetupFoldersTab(tabFolders);

            // Tab 2: Jobs
            var tabJobs = new TabPage("Backup Jobs");
            _tabControl.TabPages.Add(tabJobs);
            SetupJobsTab(tabJobs);

            // Tab 3: Versions
            var tabVersions = new TabPage("File Versions");
            _tabControl.TabPages.Add(tabVersions);
            SetupVersionsTab(tabVersions);

            // Tab 4: Snapshots
            var tabSnapshots = new TabPage("Snapshots");
            _tabControl.TabPages.Add(tabSnapshots);
            SetupSnapshotsTab(tabSnapshots);

            // Tab 5: Changes
            var tabChanges = new TabPage("File Changes");
            _tabControl.TabPages.Add(tabChanges);
            SetupChangesTab(tabChanges);

            // Status bar
            _lblStatus = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9),
                Padding = new Padding(5, 0, 0, 0)
            };
            mainLayout.Controls.Add(_lblStatus, 0, 1);

            // Timers
            _changeTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _changeTimer.Tick += ProcessChangeEvents;
            _changeTimer.Start();

            _statusTimer = new System.Windows.Forms.Timer { Interval = 5000 };
            _statusTimer.Tick += UpdateStatus;
            _statusTimer.Start();

            // Event handlers
            _tabControl.SelectedIndexChanged += TabControl_SelectedIndexChanged;
            FormClosing += OnFormClosing;
        }

        private void SetupFoldersTab(TabPage tab)
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));
            tab.Controls.Add(layout);

            _lvFolders = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false,
                HideSelection = false
            };
            _lvFolders.Columns.Add("Name", 150);
            _lvFolders.Columns.Add("Path", 300);
            _lvFolders.Columns.Add("Subdirs", 60);
            _lvFolders.Columns.Add("Filters", 120);
            _lvFolders.SelectedIndexChanged += LvFolders_SelectedIndexChanged;
            layout.Controls.Add(_lvFolders, 0, 0);

            var btnPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(5) };
            _btnAddFolder = new Button { Text = "Add Folder", AutoSize = true, Margin = new Padding(5) };
            _btnAddFolder.Click += BtnAddFolder_Click;
            _btnRemoveFolder = new Button { Text = "Remove", AutoSize = true, Margin = new Padding(5), Enabled = false };
            _btnRemoveFolder.Click += BtnRemoveFolder_Click;
            _btnBackupNow = new Button { Text = "Backup Now", AutoSize = true, Margin = new Padding(5), Enabled = false };
            _btnBackupNow.Click += BtnBackupNow_Click;
            _btnCreateSnapshot = new Button { Text = "Create Snapshot", AutoSize = true, Margin = new Padding(5), Enabled = false };
            _btnCreateSnapshot.Click += BtnCreateSnapshot_Click;
            btnPanel.Controls.AddRange(new Control[] { _btnAddFolder, _btnRemoveFolder, _btnBackupNow, _btnCreateSnapshot });
            layout.Controls.Add(btnPanel, 0, 1);
        }

        private void SetupJobsTab(TabPage tab)
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));
            tab.Controls.Add(layout);

            _lvJobs = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false,
                HideSelection = false
            };
            _lvJobs.Columns.Add("Folder", 200);
            _lvJobs.Columns.Add("Schedule", 100);
            _lvJobs.Columns.Add("Next Run", 130);
            _lvJobs.Columns.Add("Last Run", 130);
            _lvJobs.Columns.Add("Status", 80);
            _lvJobs.SelectedIndexChanged += LvJobs_SelectedIndexChanged;
            layout.Controls.Add(_lvJobs, 0, 0);

            var btnPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(5) };
            _btnAddJob = new Button { Text = "Add Job", AutoSize = true, Margin = new Padding(5) };
            _btnAddJob.Click += BtnAddJob_Click;
            _btnEditJob = new Button { Text = "Edit", AutoSize = true, Margin = new Padding(5), Enabled = false };
            _btnEditJob.Click += BtnEditJob_Click;
            _btnDeleteJob = new Button { Text = "Delete", AutoSize = true, Margin = new Padding(5), Enabled = false };
            _btnDeleteJob.Click += BtnDeleteJob_Click;
            _btnToggleJob = new Button { Text = "Disable", AutoSize = true, Margin = new Padding(5), Enabled = false };
            _btnToggleJob.Click += BtnToggleJob_Click;
            btnPanel.Controls.AddRange(new Control[] { _btnAddJob, _btnEditJob, _btnDeleteJob, _btnToggleJob });
            layout.Controls.Add(btnPanel, 0, 1);
        }

        private void SetupVersionsTab(TabPage tab)
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));
            tab.Controls.Add(layout);

            _lvVersions = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false,
                HideSelection = false
            };
            _lvVersions.Columns.Add("Version", 60);
            _lvVersions.Columns.Add("Date", 150);
            _lvVersions.Columns.Add("Size", 80);
            _lvVersions.Columns.Add("Hash", 250);
            _lvVersions.SelectedIndexChanged += LvVersions_SelectedIndexChanged;
            layout.Controls.Add(_lvVersions, 0, 0);

            var btnPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(5) };
            _btnRestoreVersion = new Button { Text = "Restore", AutoSize = true, Margin = new Padding(5), Enabled = false };
            _btnRestoreVersion.Click += BtnRestoreVersion_Click;
            _btnCompareVersion = new Button { Text = "Compare", AutoSize = true, Margin = new Padding(5), Enabled = false };
            _btnCompareVersion.Click += BtnCompareVersion_Click;
            _btnOpenVersionFolder = new Button { Text = "Open Folder", AutoSize = true, Margin = new Padding(5), Enabled = false };
            _btnOpenVersionFolder.Click += BtnOpenVersionFolder_Click;
            btnPanel.Controls.AddRange(new Control[] { _btnRestoreVersion, _btnCompareVersion, _btnOpenVersionFolder });
            layout.Controls.Add(btnPanel, 0, 1);
        }

        private void SetupSnapshotsTab(TabPage tab)
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));
            tab.Controls.Add(layout);

            _lvSnapshots = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false,
                HideSelection = false
            };
            _lvSnapshots.Columns.Add("Name", 200);
            _lvSnapshots.Columns.Add("Date", 150);
            _lvSnapshots.Columns.Add("Files", 60);
            _lvSnapshots.SelectedIndexChanged += LvSnapshots_SelectedIndexChanged;
            layout.Controls.Add(_lvSnapshots, 0, 0);

            var btnPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(5) };
            _btnRestoreSnapshot = new Button { Text = "Restore Snapshot", AutoSize = true, Margin = new Padding(5), Enabled = false };
            _btnRestoreSnapshot.Click += BtnRestoreSnapshot_Click;
            _btnCompareSnapshot = new Button { Text = "Compare", AutoSize = true, Margin = new Padding(5), Enabled = false };
            _btnCompareSnapshot.Click += BtnCompareSnapshot_Click;
            btnPanel.Controls.AddRange(new Control[] { _btnRestoreSnapshot, _btnCompareSnapshot });
            layout.Controls.Add(btnPanel, 0, 1);
        }

        private void SetupChangesTab(TabPage tab)
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 1 };
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tab.Controls.Add(layout);

            _lvChanges = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false,
                HideSelection = false
            };
            _lvChanges.Columns.Add("Time", 100);
            _lvChanges.Columns.Add("File", 350);
            _lvChanges.Columns.Add("Change", 80);
            layout.Controls.Add(_lvChanges, 0, 0);
        }

        private void SetupUI()
        {
            RefreshFolders();
            RefreshJobs();
            UpdateStatus(null, null);
        }

        // ==========================================
        // Event Handlers
        // ==========================================

        private void OnJobCompleted(BackupJob job, bool success, string? error)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action<BackupJob, bool, string?>(OnJobCompleted), job, success, error);
                return;
            }
            RefreshJobs();
            RefreshSnapshots();
        }

        private void OnNextJobChanged(BackupJob? job)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action<BackupJob?>(OnNextJobChanged), job);
                return;
            }
            UpdateStatus(null, null);
        }

        private void TabControl_SelectedIndexChanged(object? sender, EventArgs e)
        {
            switch (_tabControl.SelectedIndex)
            {
                case 0: RefreshFolders(); break;
                case 1: RefreshJobs(); break;
                case 2: RefreshVersions(); break;
                case 3: RefreshSnapshots(); break;
            }
        }

        private void OnFormClosing(object? sender, FormClosingEventArgs e)
        {
            _changeTimer?.Stop();
            _statusTimer?.Stop();
            _schedulerService?.Stop();
            _schedulerService?.Dispose();
            SaveConfig();
        }

        // ==========================================
        // Folder Management
        // ==========================================

        private void RefreshFolders()
        {
            _lvFolders.Items.Clear();
            var folders = _schedulerService.GetWatchedFolders();
            foreach (var folder in folders)
            {
                var item = new ListViewItem(Path.GetFileName(folder.Path ?? folder.Id ?? "unknown"));
                item.SubItems.Add(folder.Path ?? "");
                item.SubItems.Add(folder.IncludeSubdirectories ? "Yes" : "No");
                item.SubItems.Add(string.IsNullOrEmpty(folder.FileFilters) ? "All files" : folder.FileFilters);
                item.Tag = folder;
                _lvFolders.Items.Add(item);
            }
        }

        private void LvFolders_SelectedIndexChanged(object? sender, EventArgs e)
        {
            _selectedFolder = _lvFolders.SelectedItems.Count > 0
                ? _lvFolders.SelectedItems[0].Tag as WatchedFolder
                : null;

            _btnRemoveFolder.Enabled = _selectedFolder != null;
            _btnBackupNow.Enabled = _selectedFolder != null;
            _btnCreateSnapshot.Enabled = _selectedFolder != null;

            if (_selectedFolder != null)
            {
                RefreshVersions();
                RefreshSnapshots();
            }
            else
            {
                _lvVersions.Items.Clear();
                _lvSnapshots.Items.Clear();
            }
        }

        private void BtnAddFolder_Click(object? sender, EventArgs e)
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = "Select folder to watch",
                UseDescriptionForTitle = true
            };

            if (dialog.ShowDialog() == DialogResult.OK)
            {
                var folder = new WatchedFolder
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Path = dialog.SelectedPath,
                    IncludeSubdirectories = true,
                    FileFilters = "",
                    AddedAt = DateTime.Now
                };

                _schedulerService.AddFolder(folder);
                RefreshFolders();
                SaveConfig();
            }
        }

        private void BtnRemoveFolder_Click(object? sender, EventArgs e)
        {
            if (_selectedFolder == null) return;

            if (MessageBox.Show($"Remove '{_selectedFolder.Path}' from TimeVault?",
                "Confirm Remove", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                _schedulerService.RemoveFolder(_selectedFolder.Id!);
                RefreshFolders();
                SaveConfig();
            }
        }

        private void BtnBackupNow_Click(object? sender, EventArgs e)
        {
            if (_selectedFolder == null) return;

            var job = new BackupJob
            {
                Id = Guid.NewGuid().ToString("N"),
                WatchedFolderId = _selectedFolder.Id,
                Schedule = "manual",
                NextRunAt = DateTime.Now,
                IsEnabled = true
            };

            var success = _backupService.ExecuteJob(job, _selectedFolder);

            if (success)
            {
                var storagePath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "TimeVault", "Storage");
                MessageBox.Show(
                    $"Backup completed successfully!\n\n" +
                    $"Files saved to content-addressable storage:\n{storagePath}\n\n" +
                    $"Snapshot created in Snapshots tab.",
                    "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show($"Backup failed: {job.LastError}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            RefreshSnapshots();
            RefreshVersions();
        }

        private void BtnCreateSnapshot_Click(object? sender, EventArgs e)
        {
            if (_selectedFolder == null) return;

            using var input = new InputDialog("Snapshot Name", "Enter a name for this snapshot:");
            if (input.ShowDialog() == DialogResult.OK && !string.IsNullOrWhiteSpace(input.Response))
            {
                var snapshot = _backupService.BackupFolder(_selectedFolder);
                if (snapshot != null)
                {
                    snapshot.Name = input.Response;
                    _snapshots.Add(snapshot);
                    SaveConfig();
                    MessageBox.Show($"Snapshot '{input.Response}' created!", "Success",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    RefreshSnapshots();
                }
                else
                {
                    MessageBox.Show("Failed to create snapshot.", "Error",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // ==========================================
        // Job Management
        // ==========================================

        private void RefreshJobs()
        {
            _lvJobs.Items.Clear();
            var nextJob = _schedulerService.GetNextJob();
            if (nextJob != null)
            {
                AddJobToList(nextJob);
            }
        }

        private void AddJobToList(BackupJob job)
        {
            var folder = _schedulerService.GetWatchedFolders().FirstOrDefault(f => f.Id == job.WatchedFolderId);
            var item = new ListViewItem(folder?.Path ?? job.WatchedFolderId ?? "Unknown");
            item.SubItems.Add(job.Schedule ?? "Manual");
            item.SubItems.Add(job.NextRunAt.ToString("yyyy-MM-dd HH:mm"));
            item.SubItems.Add(job.LastRunAt?.ToString("yyyy-MM-dd HH:mm") ?? "Never");
            item.SubItems.Add(job.IsEnabled ? "Enabled" : "Disabled");
            item.Tag = job;
            _lvJobs.Items.Add(item);
        }

        private void LvJobs_SelectedIndexChanged(object? sender, EventArgs e)
        {
            _selectedJob = _lvJobs.SelectedItems.Count > 0
                ? _lvJobs.SelectedItems[0].Tag as BackupJob
                : null;

            _btnEditJob.Enabled = _selectedJob != null;
            _btnDeleteJob.Enabled = _selectedJob != null;
            _btnToggleJob.Enabled = _selectedJob != null;

            if (_selectedJob != null)
            {
                _btnToggleJob.Text = _selectedJob.IsEnabled ? "Disable" : "Enable";
            }
        }

        private void BtnAddJob_Click(object? sender, EventArgs e)
        {
            if (_lvFolders.Items.Count == 0)
            {
                MessageBox.Show("Add a watched folder first.", "No Folders",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using var dialog = new JobDialog(_schedulerService.GetWatchedFolders());
            if (dialog.ShowDialog() == DialogResult.OK && dialog.Job != null)
            {
                _schedulerService.AddOrUpdateJob(dialog.Job);
                RefreshJobs();
                SaveConfig();
            }
        }

        private void BtnEditJob_Click(object? sender, EventArgs e)
        {
            if (_selectedJob == null) return;

            using var dialog = new JobDialog(_schedulerService.GetWatchedFolders(), _selectedJob);
            if (dialog.ShowDialog() == DialogResult.OK && dialog.Job != null)
            {
                _schedulerService.AddOrUpdateJob(dialog.Job);
                RefreshJobs();
                SaveConfig();
            }
        }

        private void BtnDeleteJob_Click(object? sender, EventArgs e)
        {
            if (_selectedJob == null) return;

            if (MessageBox.Show("Delete this backup job?", "Confirm Delete",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                _selectedJob.IsEnabled = false;
                RefreshJobs();
                SaveConfig();
            }
        }

        private void BtnToggleJob_Click(object? sender, EventArgs e)
        {
            if (_selectedJob == null) return;

            _selectedJob.IsEnabled = !_selectedJob.IsEnabled;
            RefreshJobs();
            SaveConfig();
        }

        // ==========================================
        // Version History
        // ==========================================

        private void RefreshVersions()
        {
            _lvVersions.Items.Clear();
            if (_selectedFolder == null) return;

            var folderPath = _selectedFolder.Path;
            if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath)) return;

            var files = Directory.GetFiles(folderPath, "*.*", _selectedFolder.IncludeSubdirectories
                ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);

            foreach (var file in files)
            {
                if (!_backupService.MatchesFilter(file, _selectedFolder.FileFilters)) continue;

                var versions = _versionService.GetVersions(file);
                foreach (var version in versions)
                {
                    var item = new ListViewItem(version.VersionNumber.ToString());
                    item.SubItems.Add(version.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"));
                    item.SubItems.Add(FormatFileSize(version.SizeBytes));
                    item.SubItems.Add(version.Hash?.Substring(0, Math.Min(16, version.Hash?.Length ?? 0)) + "...");
                    item.Tag = version;
                    _lvVersions.Items.Add(item);
                }
            }
        }

        private void LvVersions_SelectedIndexChanged(object? sender, EventArgs e)
        {
            _selectedVersion = _lvVersions.SelectedItems.Count > 0
                ? _lvVersions.SelectedItems[0].Tag as FileVersion
                : null;

            _btnRestoreVersion.Enabled = _selectedVersion != null;
            _btnCompareVersion.Enabled = _selectedVersion != null && _selectedSnapshot != null;
            _btnOpenVersionFolder.Enabled = _selectedVersion != null;
        }

        private void BtnRestoreVersion_Click(object? sender, EventArgs e)
        {
            if (_selectedVersion == null) return;

            using var dialog = new SaveFileDialog
            {
                FileName = Path.GetFileName(_selectedVersion.FilePath),
                Filter = "All Files|*.*",
                Title = "Restore to location"
            };

            if (dialog.ShowDialog() == DialogResult.OK)
            {
                var success = _backupService.RestoreFile(_selectedVersion.Id!, dialog.FileName);
                MessageBox.Show(success ? "File restored successfully!" : "Restore failed.",
                    success ? "Success" : "Error", MessageBoxButtons.OK,
                    success ? MessageBoxIcon.Information : MessageBoxIcon.Error);
            }
        }

        private void BtnCompareVersion_Click(object? sender, EventArgs e)
        {
            if (_selectedVersion == null || _selectedSnapshot == null) return;

            var diff = _compareService.CompareFileWithSnapshot(_selectedVersion.FilePath!, _selectedSnapshot);
            MessageBox.Show($"File: {_selectedVersion.FilePath}\nChange: {diff.ChangeType}\nHash: {diff.NewHash}",
                "Comparison Result", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void BtnOpenVersionFolder_Click(object? sender, EventArgs e)
        {
            if (_selectedVersion == null) return;

            var folder = Path.GetDirectoryName(_selectedVersion.FilePath);
            if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
            {
                System.Diagnostics.Process.Start("explorer.exe", folder);
            }
        }

        // ==========================================
        // Snapshots
        // ==========================================

        private void RefreshSnapshots()
        {
            _lvSnapshots.Items.Clear();
            if (_selectedFolder == null) return;

            var folderPath = _selectedFolder.Path;
            if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath)) return;

            var files = Directory.GetFiles(folderPath, "*.*", _selectedFolder.IncludeSubdirectories
                ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly);

            var versionMap = new Dictionary<string, string>();
            int fileCount = 0;

            foreach (var file in files)
            {
                if (!_backupService.MatchesFilter(file, _selectedFolder.FileFilters)) continue;
                fileCount++;

                var latest = _versionService.GetLatestVersion(file);
                if (latest != null)
                {
                    var relativePath = Path.GetRelativePath(folderPath, file);
                    versionMap[relativePath] = latest.Hash!;
                }
            }

            // Create a virtual "current state" snapshot
            var currentSnapshot = new Snapshot
            {
                Id = "current",
                Name = "Current State",
                CreatedAt = DateTime.Now,
                WatchedFolderId = _selectedFolder.Id,
                FileVersions = string.Join(";", versionMap.Select(kvp => $"{kvp.Key}={kvp.Value}"))
            };

            var item = new ListViewItem(currentSnapshot.Name);
            item.SubItems.Add(currentSnapshot.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"));
            item.SubItems.Add(fileCount.ToString());
            item.Tag = currentSnapshot;
            _lvSnapshots.Items.Add(item);

            // Add persisted snapshots for this folder
            foreach (var snapshot in _snapshots.Where(s => s.WatchedFolderId == _selectedFolder.Id && s.Id != "current"))
            {
                var count = snapshot.FileVersions?.Split(';', StringSplitOptions.RemoveEmptyEntries).Length ?? 0;
                var snapItem = new ListViewItem(snapshot.Name);
                snapItem.SubItems.Add(snapshot.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"));
                snapItem.SubItems.Add(count.ToString());
                snapItem.Tag = snapshot;
                _lvSnapshots.Items.Add(snapItem);
            }
        }

        private void LvSnapshots_SelectedIndexChanged(object? sender, EventArgs e)
        {
            _selectedSnapshot = _lvSnapshots.SelectedItems.Count > 0
                ? _lvSnapshots.SelectedItems[0].Tag as Snapshot
                : null;

            _btnRestoreSnapshot.Enabled = _selectedSnapshot != null;
            _btnCompareSnapshot.Enabled = _selectedSnapshot != null;
            _btnCompareVersion.Enabled = _selectedVersion != null && _selectedSnapshot != null;
        }

        private void BtnRestoreSnapshot_Click(object? sender, EventArgs e)
        {
            if (_selectedSnapshot == null || _selectedFolder == null) return;

            using var dialog = new FolderBrowserDialog
            {
                Description = "Select folder to restore snapshot to",
                UseDescriptionForTitle = true
            };

            if (dialog.ShowDialog() != DialogResult.OK) return;

            // Ask restore mode
            var result = MessageBox.Show(
                "Choose restore mode:\n\n" +
                "• Yes = Full Restore (match snapshot exactly - DELETE extra files in destination)\n" +
                "• No = Partial Restore (restore missing/modified files, keep extra files)\n" +
                "• Cancel = Abort",
                "Restore Mode", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

            if (result == DialogResult.Cancel) return;
            bool fullRestore = (result == DialogResult.Yes);

            var entries = _selectedSnapshot.FileVersions?.Split(';', StringSplitOptions.RemoveEmptyEntries) ?? Array.Empty<string>();
            var snapshotFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int restored = 0, failed = 0, deleted = 0;

            // Build set of files in snapshot
            foreach (var entry in _selectedSnapshot.FileVersions?.Split(';', StringSplitOptions.RemoveEmptyEntries) ?? Array.Empty<string>())
            {
                var parts = entry.Split('=', 2);
                if (parts.Length == 2)
                    snapshotFiles.Add(parts[0].Replace('/', '\\'));
            }

            // Restore files from snapshot
            foreach (var entry in entries)
            {
                var parts = entry.Split('=', 2);
                if (parts.Length == 2)
                {
                    var destPath = Path.Combine(dialog.SelectedPath, parts[0]);
                    if (_backupService.RestoreFile(_selectedSnapshot, parts[0], destPath))
                        restored++;
                    else
                        failed++;
                }
            }

            // Full restore: delete files in destination that aren't in snapshot
            if (fullRestore && Directory.Exists(dialog.SelectedPath))
            {
                var destFiles = Directory.GetFiles(dialog.SelectedPath, "*.*", SearchOption.AllDirectories);
                foreach (var destFile in destFiles)
                {
                    var relativePath = Path.GetRelativePath(dialog.SelectedPath, destFile).Replace('/', '\\');
                    if (!snapshotFiles.Contains(relativePath))
                    {
                        try
                        {
                            File.Delete(destFile);
                            deleted++;
                        }
                        catch { }
                    }
                }

                // Remove empty directories
                var dirs = Directory.GetDirectories(dialog.SelectedPath, "*", SearchOption.AllDirectories)
                    .OrderByDescending(d => d.Length);
                foreach (var dir in dirs)
                {
                    try { if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); }
                    catch { }
                }
            }

            MessageBox.Show($"Restored: {restored} | Failed: {failed} | Deleted: {deleted}", "Restore Complete",
                MessageBoxButtons.OK, failed == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        private void BtnCompareSnapshot_Click(object? sender, EventArgs e)
        {
            if (_selectedSnapshot == null) return;

            if (_selectedFolder == null) return;

            var diff = _compareService.CompareSnapshots(_selectedSnapshot, _selectedSnapshot);
            MessageBox.Show($"Snapshot: {_selectedSnapshot.Name}\nFiles: {diff.UnchangedFiles.Count} unchanged",
                "Comparison", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ==========================================
        // Change Events
        // ==========================================

        private void ProcessChangeEvents(object? sender, EventArgs e)
        {
            var changes = new List<ChangeEvent>();

            lock (_pendingChanges)
            {
                while (_eventQueue.TryDequeue(out var evt))
                {
                    changes.Add(evt);
                }
            }

            foreach (var change in changes)
            {
                var item = new ListViewItem(change.OccurredAt.ToString("HH:mm:ss"));
                item.SubItems.Add(change.FilePath ?? "");
                item.SubItems.Add(change.ChangeType ?? "");
                _lvChanges.Items.Insert(0, item);

                // Auto-version on change
                if (change.ChangeType == "Created" || change.ChangeType == "Modified")
                {
                    if (File.Exists(change.FilePath))
                    {
                        _versionService.SaveVersion(change.FilePath);
                    }
                }

                // Keep only last 100 items
                while (_lvChanges.Items.Count > 100)
                {
                    _lvChanges.Items.RemoveAt(_lvChanges.Items.Count - 1);
                }
            }

            if (changes.Count > 0)
            {
                RefreshVersions();
            }
        }

        // ==========================================
        // Status & Config
        // ==========================================

        private void UpdateStatus(object? sender, EventArgs e)
        {
            var folders = _schedulerService.GetWatchedFolders();
            var nextJob = _schedulerService.GetNextJob();

            _lblStatus.Text = $"Folders: {folders.Count} | " +
                (nextJob != null ? $"Next job: {nextJob.Schedule} at {nextJob.NextRunAt:HH:mm}" : "No scheduled jobs") +
                $" | Storage: {FormatFileSize(GetStorageSize())}";
        }

        private long GetStorageSize()
        {
            try
            {
                return Directory.GetFiles(_storageRoot, "*.*", SearchOption.AllDirectories)
                    .Sum(f => new FileInfo(f).Length);
            }
            catch { return 0; }
        }

        private void LoadConfig()
        {
            try
            {
                if (File.Exists(_configPath))
                {
                    var json = File.ReadAllText(_configPath);
                    var config = System.Text.Json.JsonSerializer.Deserialize<Config>(json);

                    if (config?.Folders != null)
                    {
                        foreach (var folder in config.Folders)
                        {
                            // Ensure job has correct folder reference
                            if (folder.Job != null)
                            {
                                folder.Job.WatchedFolderId = folder.Id;
                            }
                            _schedulerService.AddFolder(folder, folder.Job);
                        }
                    }
                    if (config?.Snapshots != null)
                    {
                        _snapshots.AddRange(config.Snapshots);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"LoadConfig error: {ex.Message}");
            }
        }

        private void SaveConfig()
        {
            try
            {
                var config = new Config
                {
                    Folders = _schedulerService.GetWatchedFolders(),
                    Snapshots = _snapshots
                };
                var json = System.Text.Json.JsonSerializer.Serialize(config, new System.Text.Json.JsonSerializerOptions
                {
                    WriteIndented = true
                });
                File.WriteAllText(_configPath, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"SaveConfig error: {ex.Message}");
            }
        }

        private static string FormatFileSize(long bytes)
        {
            string[] units = { "B", "KB", "MB", "GB" };
            int unit = 0;
            double size = bytes;
            while (size >= 1024 && unit < units.Length - 1)
            {
                size /= 1024;
                unit++;
            }
            return $"{size:0.##} {units[unit]}";
        }

        private class Config
        {
            public List<WatchedFolder> Folders { get; set; } = new();
            public List<Snapshot> Snapshots { get; set; } = new();
        }
    }
}