using System;

namespace TimeVault.Core.DataStructures
{
    public class LinkedStack<T>
    {
        private class Node
        {
            public T Data;

            public Node Next;

            public Node(T data)
            {
                Data = data;
                Next = null;
            }
        }

        private Node top;

        private int count;

        public LinkedStack()
        {
            top = null;

            count = 0;
        }

        public int Count
        {
            get { return count; }
        }

        public bool IsEmpty()
        {
            return top == null;
        }

        public void Push(T item)
        {
            Node newNode = new Node(item);

            newNode.Next = top;

            top = newNode;

            count++;
        }

        public T Pop()
        {
            if (IsEmpty())
            {
                throw new InvalidOperationException("The stack is empty.");
            }

            T value = top.Data;

            top = top.Next;

            count--;

            return value;
        }

        public T Peek()
        {
            if (IsEmpty())
            {
                throw new InvalidOperationException("The stack is empty.");
            }

            return top.Data;
        }

        public void Clear()
        {
            top = null;

            count = 0;
        }
    }
}

