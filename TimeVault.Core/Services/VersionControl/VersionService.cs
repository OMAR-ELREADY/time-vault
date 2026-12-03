using System;
using System.Collections.Generic;
using System.IO;
using TimeVault.Core.DataStructures;
using TimeVault.Core.Models;
using TimeVault.Core.Services.Hashing;

namespace TimeVault.Core.Services.VersionControl
{
    // Manages file versioning: computes hashes, stores content by hash (deduplication),
    // maintains version history per file via VersionList.
    public class VersionService
    {
        private readonly HashService _hashService;
        private readonly string _storageRoot;
        private readonly Dictionary<string, VersionList> _versionsByFile = new();

        public VersionService(HashService hashService, string storageRoot)
        {
            _hashService = hashService ?? throw new ArgumentNullException(nameof(hashService));
            _storageRoot = storageRoot ?? throw new ArgumentNullException(nameof(storageRoot));

            if (!Directory.Exists(_storageRoot))
                Directory.CreateDirectory(_storageRoot);
        }

        // Computes hash of file, stores content by hash (deduplication),
        // creates FileVersion with version number, adds to VersionList.
        public FileVersion? SaveVersion(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                return null;

            string hash = _hashService.ComputeHash(filePath);
            string? existingVersionId = GetVersionIdByHash(hash);
            if (existingVersionId != null)
            {
                // Content already stored - return existing version info
                var existingVersion = GetVersionById(existingVersionId);
                if (existingVersion != null)
                    return existingVersion;
            }

            // Store new content by hash
            string storagePath = GetStoragePath(hash);
            string? storageDir = Path.GetDirectoryName(storagePath);
            if (!string.IsNullOrEmpty(storageDir) && !Directory.Exists(storageDir))
                Directory.CreateDirectory(storageDir);

            File.Copy(filePath, storagePath, overwrite: true);

            // Determine next version number for this file
            int versionNumber = 1;
            if (_versionsByFile.TryGetValue(filePath, out var list))
            {
                var latest = list.GetLatest();
                if (latest != null)
                    versionNumber = latest.VersionNumber + 1;
            }

            var version = new FileVersion
            {
                Id = Guid.NewGuid().ToString("N"),
                FilePath = filePath,
                Hash = hash,
                SizeBytes = new FileInfo(filePath).Length,
                CreatedAt = DateTime.Now,
                VersionNumber = versionNumber
            };

            // Add to per-file version list
            if (!_versionsByFile.TryGetValue(filePath, out list))
            {
                list = new VersionList();
                _versionsByFile[filePath] = list;
            }
            list.Add(version);

            return version;
        }

        // Restores a file by its version ID.
        public bool RestoreVersion(string versionId, string destinationPath)
        {
            if (string.IsNullOrWhiteSpace(versionId) || string.IsNullOrWhiteSpace(destinationPath))
                return false;

            var version = GetVersionById(versionId);
            if (version == null)
                return false;

            string storagePath = GetStoragePath(version.Hash ?? string.Empty);
            if (!File.Exists(storagePath))
                return false;

            string? destDir = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(destDir) && !Directory.Exists(destDir))
                Directory.CreateDirectory(destDir);

            File.Copy(storagePath, destinationPath, overwrite: true);
            return true;
        }

        // Restores a file by its content hash (from snapshot).
        public bool RestoreByHash(string hash, string destinationPath)
        {
            if (string.IsNullOrWhiteSpace(hash) || string.IsNullOrWhiteSpace(destinationPath))
                return false;

            string storagePath = GetStoragePath(hash);
            if (!File.Exists(storagePath))
                return false;

            string? destDir = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(destDir) && !Directory.Exists(destDir))
                Directory.CreateDirectory(destDir);

            File.Copy(storagePath, destinationPath, overwrite: true);
            return true;
        }

        // Gets all versions for a specific file.
        public List<FileVersion> GetVersions(string filePath)
        {
            if (_versionsByFile.TryGetValue(filePath, out var list))
                return list.GetAll();
            return new List<FileVersion>();
        }

        // Gets the latest version for a file.
        public FileVersion? GetLatestVersion(string filePath)
        {
            if (_versionsByFile.TryGetValue(filePath, out var list))
                return list.GetLatest();
            return null;
        }

        // Helper: finds version ID by hash (for deduplication check).
        private string? GetVersionIdByHash(string hash)
        {
            foreach (var list in _versionsByFile.Values)
            {
                var versions = list.GetAll();
                foreach (var v in versions)
                {
                    if (string.Equals(v.Hash, hash, StringComparison.OrdinalIgnoreCase))
                        return v.Id;
                }
            }
            return null;
        }

        // Helper: get version by ID.
        private FileVersion? GetVersionById(string versionId)
        {
            foreach (var list in _versionsByFile.Values)
            {
                var versions = list.GetAll();
                foreach (var v in versions)
                {
                    if (string.Equals(v.Id, versionId, StringComparison.OrdinalIgnoreCase))
                        return v;
                }
            }
            return null;
        }

        // Storage path: _storageRoot / hash[0..1] / hash (sharded for filesystem performance).
        private string GetStoragePath(string hash)
        {
            string prefix = hash.Length >= 2 ? hash.Substring(0, 2) : hash;
            return Path.Combine(_storageRoot, prefix, hash);
        }
    }
}