using System.Collections.Generic;
using TimeVault.Core.Models;

namespace TimeVault.Core.DataStructures
{
    public class VersionList
    {
        private class Node
        {
            public FileVersion Data;

            public Node Next;

            public Node(FileVersion data)
            {
                Data = data;
                Next = null;
            }
        }

        private Node head;

        private Node tail;

        private int count;

        public VersionList()
        {
            head = null;
            tail = null;

            count = 0;
        }

        public int Count
        {
            get { return count; }
        }

        public bool IsEmpty()
        {
            return head == null;
        }

        public void Add(FileVersion version)
        {
            Node newNode = new Node(version);

            if (IsEmpty())
            {
                head = newNode;
                tail = newNode;
            }
            else
            {
                tail.Next = newNode;

                tail = newNode;
            }

            count++;
        }

        public FileVersion GetLatest()
        {
            if (IsEmpty())
            {
                return null;
            }

            return tail.Data;
        }

        public FileVersion FindByNumber(int versionNumber)
        {
            Node current = head;

            while (current != null)
            {
                if (current.Data.VersionNumber == versionNumber)
                {
                    return current.Data;
                }

                current = current.Next;
            }

            return null;
        }

        public List<FileVersion> GetAll()
        {
            List<FileVersion> result = new List<FileVersion>();

            Node current = head;

            while (current != null)
            {
                result.Add(current.Data);

                current = current.Next;
            }

            return result;
        }

        public FileVersion RemoveOldest()
        {
            if (IsEmpty())
            {
                return null;
            }

            Node oldest = head;

            head = head.Next;

            if (head == null)
            {
                tail = null;
            }

            count--;

            return oldest.Data;
        }
    }
}
