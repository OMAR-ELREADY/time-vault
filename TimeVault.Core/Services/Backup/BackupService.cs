using System;
using System.Collections.Generic;
using System.IO;
using TimeVault.Core.Models;
using TimeVault.Core.Services.VersionControl;

namespace TimeVault.Core.Services.Backup
{
    // Coordinates backup operations: runs scheduled jobs, creates snapshots, restores files.
    // Delegates versioning, hashing, and storage to VersionService.
    public class BackupService
    {
        private readonly VersionService _versionService;

        public BackupService(VersionService versionService)
        {
            _versionService = versionService ?? throw new ArgumentNullException(nameof(versionService));
        }

        // Executes a scheduled backup job for a watched folder.
        // Thread-safe: locks on the job instance to allow concurrent jobs on different folders.
        public bool ExecuteJob(BackupJob job, WatchedFolder folder)
        {
            if (job == null || folder == null || !job.IsEnabled)
                return false;

            lock (job) // Per-job lock allows concurrent jobs on different folders
            {
                if (!job.IsEnabled)
                    return false;

                try
                {
                    Snapshot? snapshot = BackupFolder(folder);
                    if (snapshot == null)
                    {
                        job.LastError = "Watched folder path is invalid or does not exist.";
                        return false;
                    }

                    job.LastRunAt = DateTime.Now;
                    job.LastError = null;
                    return true;
                }
                catch (Exception ex)
                {
                    job.LastError = ex.Message;
                    return false;
                }
            }
        }

        // Backs up all matching files in a watched folder using VersionService.
        // Returns a Snapshot with relativePath=hash mappings for CompareService.
        public Snapshot? BackupFolder(WatchedFolder folder)
        {
            if (folder == null || string.IsNullOrEmpty(folder.Path) || !Directory.Exists(folder.Path))
                return null;

            SearchOption searchOption = folder.IncludeSubdirectories
                ? SearchOption.AllDirectories
                : SearchOption.TopDirectoryOnly;

            string[] files = Directory.GetFiles(folder.Path, "*.*", searchOption);
            var versionMappings = new List<string>();

            foreach (string file in files)
            {
                if (!MatchesFilter(file, folder.FileFilters))
                    continue;

                // VersionService handles hashing, deduplication, and storage internally
                FileVersion? version = _versionService.SaveVersion(file);
                if (version != null && !string.IsNullOrEmpty(version.Hash))
                {
                    string relativePath = Path.GetRelativePath(folder.Path, file);
                    versionMappings.Add($"{relativePath}={version.Hash}");
                }
            }

            return new Snapshot
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = $"Snapshot_{DateTime.Now:yyyyMMdd_HHmmss}",
                CreatedAt = DateTime.Now,
                WatchedFolderId = folder.Id,
                FileVersions = string.Join(";", versionMappings)
            };
        }

        // Backs up a single file via VersionService.
        public FileVersion? BackupFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return null;

            return _versionService.SaveVersion(filePath);
        }

        // Restores a file by its version ID.
        public bool RestoreFile(string versionId, string destinationPath)
        {
            if (string.IsNullOrWhiteSpace(versionId) || string.IsNullOrWhiteSpace(destinationPath))
                return false;

            return _versionService.RestoreVersion(versionId, destinationPath);
        }

        // Restores a file from a snapshot using its relative path (matches "relativePath=hash" entry).
        public bool RestoreFile(Snapshot snapshot, string relativeFilePath, string destinationPath)
        {
            if (snapshot == null || string.IsNullOrWhiteSpace(snapshot.FileVersions) ||
                string.IsNullOrWhiteSpace(relativeFilePath) || string.IsNullOrWhiteSpace(destinationPath))
            {
                return false;
            }

            string normalizedTarget = relativeFilePath.Replace('/', '\\');
            string[] entries = snapshot.FileVersions.Split(';', StringSplitOptions.RemoveEmptyEntries);

            foreach (string entry in entries)
            {
                string[] parts = entry.Split('=', 2);
                if (parts.Length == 2)
                {
                    string entryPath = parts[0].Replace('/', '\\');
                    if (string.Equals(entryPath, normalizedTarget, StringComparison.OrdinalIgnoreCase))
                    {
                        return _versionService.RestoreByHash(parts[1], destinationPath);
                    }
                }
            }

            return false;
        }

        // Checks whether a file matches folder.FileFilters (e.g. ".txt,.cs"); empty = all files.
        private bool MatchesFilter(string filePath, string? fileFilters)
        {
            if (string.IsNullOrWhiteSpace(fileFilters))
                return true;

            string extension = Path.GetExtension(filePath);
            string[] filters = fileFilters.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            foreach (string filter in filters)
            {
                string normalized = filter.StartsWith(".") ? filter : "." + filter;
                if (string.Equals(extension, normalized, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }
    }
}