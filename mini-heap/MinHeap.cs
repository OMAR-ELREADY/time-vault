using System;
using System.Collections.Generic;

namespace TimeVault.Core.DataStructures
{
    public class MinHeap<T> where T : IComparable<T>
    {
        private List<T> items;

        public MinHeap()
        {
            items = new List<T>();
        }

        public int Count
        {
            get { return items.Count; }
        }

        public bool IsEmpty()
        {
            return items.Count == 0;
        }

        public void Add(T item)
        {
            items.Add(item);
            MoveUp(items.Count - 1);
        }

        public T Peek()
        {
            if (IsEmpty())
            {
                throw new InvalidOperationException("The heap is empty.");
            }

            return items[0];
        }

        public T RemoveMin()
        {
            if (IsEmpty())
            {
                throw new InvalidOperationException("The heap is empty.");
            }

            T min = items[0];
            int lastIndex = items.Count - 1;
            items[0] = items[lastIndex];
            items.RemoveAt(lastIndex);

            if (items.Count > 0)
            {
                MoveDown(0);
            }

            return min;
        }

        public void Clear()
        {
            items.Clear();
        }

        private void MoveUp(int index)
        {
            while (index > 0)
            {
                int parentIndex = (index - 1) / 2;

                if (items[index].CompareTo(items[parentIndex]) >= 0)
                {
                    break;
                }

                Swap(index, parentIndex);
                index = parentIndex;
            }
        }

        private void MoveDown(int index)
        {
            int size = items.Count;

            while (true)
            {
                int leftIndex = 2 * index + 1;
                int rightIndex = 2 * index + 2;
                int smallestIndex = index;

                if (leftIndex < size && items[leftIndex].CompareTo(items[smallestIndex]) < 0)
                {
                    smallestIndex = leftIndex;
                }

                if (rightIndex < size && items[rightIndex].CompareTo(items[smallestIndex]) < 0)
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

        private void Swap(int firstIndex, int secondIndex)
        {
            T temp = items[firstIndex];
            items[firstIndex] = items[secondIndex];
            items[secondIndex] = temp;
        }
    }
}
