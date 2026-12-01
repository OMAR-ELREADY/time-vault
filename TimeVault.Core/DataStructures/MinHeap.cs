using System;
using System.Collections.Generic;
using TimeVault.Core.Models;

namespace TimeVault.Core.DataStructures
{
    // Min-heap for scheduling backup jobs by NextRunAt (earliest first)
    // Used by SchedulerService to get the next job to run.
    public class MinHeap
    {
        private List<BackupJob> _items = new();

        public MinHeap()
        {
        }

        // Number of jobs in the heap
        public int Count => _items.Count;

        // True if heap has no jobs
        public bool IsEmpty => _items.Count == 0;

        // Add a job to the heap. O(log n).
        public void Add(BackupJob item)
        {
            _items.Add(item);
            MoveUp(_items.Count - 1);
        }

        // Return the job with earliest NextRunAt without removing it. O(1).
        public BackupJob? Peek()
        {
            if (IsEmpty)
            {
                throw new InvalidOperationException("The heap is empty.");
            }
            return _items[0];
        }

        // Remove and return the job with earliest NextRunAt. O(log n).
        public BackupJob? RemoveMin()
        {
            if (IsEmpty)
            {
                throw new InvalidOperationException("The heap is empty.");
            }

            BackupJob min = _items[0];
            int lastIndex = _items.Count - 1;
            _items[0] = _items[lastIndex];
            _items.RemoveAt(lastIndex);

            if (_items.Count > 0)
            {
                MoveDown(0);
            }

            return min;
        }

        // Remove all jobs. O(1).
        public void Clear()
        {
            _items.Clear();
        }

        // Bubble up: move item at index up until heap property restored.
        private void MoveUp(int index)
        {
            while (index > 0)
            {
                int parentIndex = (index - 1) / 2;

                if (_items[index].CompareTo(_items[parentIndex]) >= 0)
                {
                    break;
                }

                Swap(index, parentIndex);
                index = parentIndex;
            }
        }

        // Sift down: move item at index down until heap property restored.
        private void MoveDown(int index)
        {
            int size = _items.Count;

            while (true)
            {
                int leftIndex = 2 * index + 1;
                int rightIndex = 2 * index + 2;
                int smallestIndex = index;

                if (leftIndex < size && _items[leftIndex].CompareTo(_items[smallestIndex]) < 0)
                {
                    smallestIndex = leftIndex;
                }

                if (rightIndex < size && _items[rightIndex].CompareTo(_items[smallestIndex]) < 0)
                {
                    smallestIndex = rightIndex;
                }

                if (smallestIndex == index)
                {
                    break;
                }

                Swap(index, smallestIndex);
                index = smallestIndex;
            }
        }

        // Swap two items in the heap.
        private void Swap(int firstIndex, int secondIndex)
        {
            BackupJob temp = _items[firstIndex];
            _items[firstIndex] = _items[secondIndex];
            _items[secondIndex] = temp;
        }
    }
}