using System;
using System.Collections.Generic;

namespace TimeVault.Core.DataStructures
{
    public class FolderNode
    {
        private string name;

        private string fullPath;

        private FolderNode parent;

        private List<FolderNode> subFolders;

        private List<string> files;

        public FolderNode(string folderName, string folderPath)
        {
            if (string.IsNullOrWhiteSpace(folderPath))
            {
                throw new ArgumentException("Folder path cannot be empty.");
            }

            name = folderName;
            fullPath = folderPath;

            parent = null;

            subFolders = new List<FolderNode>();
            files = new List<string>();
        }

        public string Name
        {
            get { return name; }
        }

        public string FullPath
        {
            get { return fullPath; }
        }

        public FolderNode Parent
        {
            get { return parent; }
        }

        public bool IsRoot()
        {
            return parent == null;
        }

        public void AddFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("File path cannot be empty.");
            }

            files.Add(filePath);
        }

        public void AddSubFolder(FolderNode child)
        {
            if (child == null)
            {
                throw new ArgumentNullException("child");
            }

            child.parent = this;

            subFolders.Add(child);
        }

        public List<FolderNode> GetSubFolders()
        {
            return new List<FolderNode>(subFolders);
        }

        public List<string> GetFiles()
        {
            return new List<string>(files);
        }

        public FolderNode FindSubFolder(string folderName)
        {
            foreach (FolderNode sub in subFolders)
            {
                if (string.Equals(sub.name, folderName, StringComparison.OrdinalIgnoreCase))
                {
                    return sub;
                }
            }

            return null;
        }

        public int CountFiles()
        {
            int total = files.Count;

            foreach (FolderNode sub in subFolders)
            {
                total = total + sub.CountFiles();
            }

            return total;
        }

        public List<string> GetAllFiles()
        {
            List<string> result = new List<string>();

            CollectFiles(result);

            return result;
        }

        private void CollectFiles(List<string> result)
        {
            foreach (string file in files)
            {
                result.Add(file);
            }

            foreach (FolderNode sub in subFolders)
            {
                sub.CollectFiles(result);
            }
        }
    }
}
