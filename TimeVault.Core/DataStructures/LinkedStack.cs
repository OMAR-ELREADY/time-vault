using System;
using TimeVault.Core.Models;

namespace TimeVault.Core.DataStructures
{
    // Stack for undo operations (stores UndoAction only)
    public class LinkedStack
    {
        // Node class: holds one UndoAction and a pointer to the next node
        private class Node
        {
            public UndoAction Data;
            public Node? Next;

            public Node(UndoAction data)
            {
                Data = data;
                Next = null;
            }
        }

        private Node? _top;
        private int _count;

        public LinkedStack()
        {
            _top = null;
            _count = 0;
        }

        // Number of items in the stack
        public int Count => _count;

        // True if stack has no items
        public bool IsEmpty => _top == null;

        // Push an item onto the top of the stack. O(1).
        public void Push(UndoAction item)
        {
            var newNode = new Node(item);
            newNode.Next = _top;
            _top = newNode;
            _count++;
        }

        // Remove and return the top item. Throws if empty. O(1).
        public UndoAction? Pop()
        {
            if (IsEmpty)
            {
                throw new InvalidOperationException("The stack is empty.");
            }

            UndoAction value = _top!.Data;
            _top = _top.Next;
            _count--;
            return value;
        }

        // Return the top item without removing it. Throws if empty. O(1).
        public UndoAction? Peek()
        {
            if (IsEmpty)
            {
                throw new InvalidOperationException("The stack is empty.");
            }

            return _top!.Data;
        }

        // Remove all items from the stack. O(1).
        public void Clear()
        {
            _top = null;
            _count = 0;
        }
    }
}