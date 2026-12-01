using System;
using System.Collections.Generic;
using TimeVault.Core.Models;

namespace TimeVault.Core.DataStructures
{
    // Linked list of file versions for a single file.
    // Maintains version history in order (head = oldest, tail = newest).
    public class VersionList
    {
        private class Node
        {
            public FileVersion Data;
            public Node? Next;

            public Node(FileVersion data)
            {
                Data = data;
                Next = null;
            }
        }

        private Node? _head;
        private Node? _tail;
        private int _count;

        public VersionList()
        {
            _head = null;
            _tail = null;
            _count = 0;
        }

        public int Count => _count;
        public bool IsEmpty => _head == null;

        // Add a version to the end (newest). O(1).
        public void Add(FileVersion version)
        {
            var newNode = new Node(version);
            if (IsEmpty)
            {
                _head = _tail = newNode;
            }
            else
            {
                _tail!.Next = newNode;
                _tail = newNode;
            }
            _count++;
        }

        // Get the newest version (tail). O(1).
        public FileVersion? GetLatest()
        {
            return _tail?.Data;
        }

        // Get version by version number. O(n).
        public FileVersion? GetByNumber(int versionNumber)
        {
            var current = _head;
            while (current != null)
            {
                if (current.Data.VersionNumber == versionNumber)
                    return current.Data;
                current = current.Next;
            }
            return null;
        }

        // Get all versions as a list (oldest first). O(n).
        public List<FileVersion> GetAll()
        {
            var result = new List<FileVersion>();
            var current = _head;
            while (current != null)
            {
                result.Add(current.Data);
                current = current.Next;
            }
            return result;
        }

        // Remove oldest version (head). O(1).
        public FileVersion? RemoveOldest()
        {
            if (IsEmpty) return null;

            var oldest = _head!.Data;
            _head = _head.Next;
            if (_head == null) _tail = null;
            _count--;
            return oldest;
        }
    }
}