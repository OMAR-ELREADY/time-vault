using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TimeVault.Core.Models;
using TimeVault.Core.Services.Hashing;
using TimeVault.Core.Services.VersionControl;

namespace TimeVault.Core.Services.Compare
{
    // Compares file versions and snapshots to detect differences.
    public class CompareService
    {
        private readonly VersionService _versionService;
        private readonly HashService _hashService;

        public CompareService(VersionService versionService, HashService hashService)
        {
            _versionService = versionService ?? throw new ArgumentNullException(nameof(versionService));
            _hashService = hashService ?? throw new ArgumentNullException(nameof(hashService));
        }

        // Compares two snapshots and returns differences.
        public SnapshotDiff CompareSnapshots(Snapshot oldSnapshot, Snapshot newSnapshot)
        {
            var diff = new SnapshotDiff
            {
                OldSnapshotId = oldSnapshot.Id,
                NewSnapshotId = newSnapshot.Id,
                OldSnapshotName = oldSnapshot.Name,
                NewSnapshotName = newSnapshot.Name
            };

            var oldEntries = ParseFileVersions(oldSnapshot.FileVersions);
            var newEntries = ParseFileVersions(newSnapshot.FileVersions);

            var allPaths = new HashSet<string>(oldEntries.Keys.Concat(newEntries.Keys), StringComparer.OrdinalIgnoreCase);

            foreach (var path in allPaths)
            {
                bool oldHas = oldEntries.TryGetValue(path, out var oldHash);
                bool newHas = newEntries.TryGetValue(path, out var newHash);

                if (oldHas && !newHas)
                {
                    diff.DeletedFiles.Add(new FileDiff { RelativePath = path, OldHash = oldHash, ChangeType = ChangeType.Deleted });
                }
                else if (!oldHas && newHas)
                {
                    diff.AddedFiles.Add(new FileDiff { RelativePath = path, NewHash = newHash, ChangeType = ChangeType.Added });
                }
                else if (oldHas && newHas && !_hashService.AreEqual(oldHash, newHash))
                {
                    diff.ModifiedFiles.Add(new FileDiff { RelativePath = path, OldHash = oldHash, NewHash = newHash, ChangeType = ChangeType.Modified });
                }
                else if (oldHas && newHas)
                {
                    diff.UnchangedFiles.Add(path);
                }
            }

            return diff;
        }

        // Compares a file on disk with a snapshot entry.
        public FileDiff CompareFileWithSnapshot(string filePath, Snapshot snapshot)
        {
            if (!File.Exists(filePath))
            {
                return new FileDiff { RelativePath = filePath, ChangeType = ChangeType.Deleted, OldHash = "" };
            }

            string currentHash = _hashService.ComputeHash(filePath);
            var entries = ParseFileVersions(snapshot.FileVersions);
            string relativePath = Path.GetFileName(filePath);

            if (entries.TryGetValue(relativePath, out var snapshotHash))
            {
                if (_hashService.AreEqual(currentHash, snapshotHash))
                {
                    return new FileDiff { RelativePath = relativePath, ChangeType = ChangeType.Unchanged, OldHash = snapshotHash, NewHash = currentHash };
                }
                else
                {
                    return new FileDiff { RelativePath = relativePath, ChangeType = ChangeType.Modified, OldHash = snapshotHash, NewHash = currentHash };
                }
            }

            return new FileDiff { RelativePath = relativePath, ChangeType = ChangeType.Added, NewHash = currentHash };
        }

        // Gets the version history for a file as a list of comparable versions.
        public List<VersionComparison> GetVersionHistory(string filePath)
        {
            var versions = _versionService.GetVersions(filePath);
            var result = new List<VersionComparison>();

            for (int i = 0; i < versions.Count; i++)
            {
                var v = versions[i];
                var comp = new VersionComparison
                {
                    Version = v,
                    IsLatest = (i == versions.Count - 1),
                    SizeChange = i > 0 ? v.SizeBytes - versions[i - 1].SizeBytes : 0,
                    TimeSincePrevious = i > 0 ? v.CreatedAt - versions[i - 1].CreatedAt : TimeSpan.Zero
                };
                result.Add(comp);
            }

            return result;
        }

        // Parses "relativePath=hash;..." format into a dictionary.
        private Dictionary<string, string> ParseFileVersions(string? fileVersions)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(fileVersions))
                return dict;

            var entries = fileVersions.Split(';', StringSplitOptions.RemoveEmptyEntries);
            foreach (var entry in entries)
            {
                var parts = entry.Split('=', 2);
                if (parts.Length == 2)
                {
                    dict[parts[0]] = parts[1];
                }
            }
            return dict;
        }
    }

    // Result of comparing two snapshots.
    public class SnapshotDiff
    {
        public string? OldSnapshotId { get; set; }
        public string? NewSnapshotId { get; set; }
        public string? OldSnapshotName { get; set; }
        public string? NewSnapshotName { get; set; }
        public List<FileDiff> AddedFiles { get; } = new();
        public List<FileDiff> ModifiedFiles { get; } = new();
        public List<FileDiff> DeletedFiles { get; } = new();
        public List<string> UnchangedFiles { get; } = new();

        public int TotalChanges => AddedFiles.Count + ModifiedFiles.Count + DeletedFiles.Count;
        public bool HasChanges => TotalChanges > 0;
    }

    // Represents a difference in a single file.
    public class FileDiff
    {
        public string? RelativePath { get; set; }
        public string? OldHash { get; set; }
        public string? NewHash { get; set; }
        public ChangeType ChangeType { get; set; }
    }

    // Version comparison with additional context.
    public class VersionComparison
    {
        public FileVersion? Version { get; set; }
        public bool IsLatest { get; set; }
        public long SizeChange { get; set; }
        public TimeSpan TimeSincePrevious { get; set; }
    }

    // Types of changes.
    public enum ChangeType
    {
        Added,
        Modified,
        Deleted,
        Unchanged
    }
}