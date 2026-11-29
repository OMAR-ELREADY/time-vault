using System;
using System.Collections.Generic;
using System.IO;

namespace TimeVault.Core.DataStructures
{
    // Tree node representing a folder in the watched hierarchy
    public class FolderNode
    {
        private string name;
        private string fullPath;
        private FolderNode? parent;
        private List<FolderNode> subFolders;
        private List<string> files;

        public FolderNode(string folderName, string folderPath)
        {
            if (string.IsNullOrWhiteSpace(folderPath))
            {
                throw new ArgumentException("Folder path cannot be empty.");
            }

            name = folderName;
            fullPath = Path.GetFullPath(folderPath);
            parent = null;
            subFolders = new List<FolderNode>();
            files = new List<string>();
        }

        // Name of this folder (not full path)
        public string Name
        {
            get { return name; }
        }

        // Full absolute path to this folder
        public string FullPath
        {
            get { return fullPath; }
        }

        // Parent folder node (null for root)
        public FolderNode? Parent
        {
            get { return parent; }
        }

        // True if this is the root of the tree
        public bool IsRoot()
        {
            return parent == null;
        }

        // Add a file (stored as absolute path)
        public void AddFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("File path cannot be empty.");
            }
            files.Add(Path.GetFullPath(filePath));
        }

        // Add a child folder, set its parent to this
        public void AddSubFolder(FolderNode child)
        {
            if (child == null)
            {
                throw new ArgumentNullException(nameof(child));
            }
            child.parent = this;
            subFolders.Add(child);
        }

        // Get a copy of subfolders (prevents external modification)
        public List<FolderNode> GetSubFolders()
        {
            return new List<FolderNode>(subFolders);
        }

        // Get a copy of files (prevents external modification)
        public List<string> GetFiles()
        {
            return new List<string>(files);
        }

        // Find a subfolder by name (case-insensitive)
        public FolderNode? FindSubFolder(string folderName)
        {
            foreach (FolderNode sub in subFolders!)
            {
                if (string.Equals(sub.name, folderName, StringComparison.OrdinalIgnoreCase))
                {
                    return sub;
                }
            }
            return null;
        }

        // Count all files in this folder and subfolders (recursive)
        public int CountFiles()
        {
            int total = files.Count;
            foreach (FolderNode sub in subFolders!)
            {
                total += sub.CountFiles();
            }
            return total;
        }

        // Get all files in this folder and subfolders (recursive)
        public List<string> GetAllFiles()
        {
            List<string> result = new List<string>();
            CollectFiles(result);
            return result;
        }

        // Helper for GetAllFiles - recursive collection
        private void CollectFiles(List<string> result)
        {
            foreach (string file in files)
            {
                result.Add(file);
            }
            foreach (FolderNode sub in subFolders!)
            {
                sub.CollectFiles(result);
            }
        }

        // Get relative path from this folder to a file
        // Useful for building Snapshot.FileVersions format: "relativePath=hash"
        public string GetRelativePath(string absoluteFilePath)
        {
            return Path.GetRelativePath(fullPath, absoluteFilePath);
        }
    }
}