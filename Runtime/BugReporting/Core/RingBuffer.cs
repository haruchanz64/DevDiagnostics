using System;
using System.Collections.Generic;

namespace Haru.Diagnostics.BugReporting
{
    /// <summary>
    /// Thread-safe fixed-capacity ring buffer that overwrites the oldest items when full,
    /// avoiding repeated reallocations during gameplay capture.
    /// </summary>
    /// <typeparam name="T">Element type stored in the buffer.</typeparam>
    public sealed class RingBuffer<T>
    {
        private readonly T[] _buffer;
        private readonly object _lock = new object();
        private int _head;
        private int _count;

        /// <summary>
        /// Gets the fixed maximum number of items this buffer can retain before overwriting the oldest entry.
        /// </summary>
        public int Capacity => _buffer.Length;

        /// <summary>
        /// Gets the current number of items stored in the buffer, between <c>0</c> and <see cref="Capacity"/>.
        /// </summary>
        public int Count
        {
            get
            {
                lock (_lock)
                    return _count;
            }
        }

        /// <summary>
        /// Initializes a new <see cref="RingBuffer{T}"/> with the specified fixed capacity.
        /// </summary>
        /// <param name="capacity">Maximum item count; must be greater than zero.</param>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="capacity"/> is less than or equal to zero.</exception>
        public RingBuffer(int capacity)
        {
            if (capacity <= 0)
                throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be positive.");
            _buffer = new T[capacity];
        }

        /// <summary>
        /// Appends <paramref name="item"/> to the buffer, overwriting the oldest stored element when full.
        /// </summary>
        /// <param name="item">The element to store.</param>
        public void Add(T item)
        {
            lock (_lock)
            {
                _buffer[_head] = item;
                _head = (_head + 1) % _buffer.Length;
                if (_count < _buffer.Length)
                    _count++;
            }
        }

        /// <summary>
        /// Returns a chronological copy of all currently buffered items from oldest to newest.
        /// </summary>
        /// <returns>A newly allocated list containing the buffered elements in insertion order.</returns>
        public List<T> Snapshot()
        {
            lock (_lock)
            {
                var result = new List<T>(_count);
                if (_count == 0)
                    return result;

                // When full, _head points to the oldest slot that will be overwritten next.
                int start = _count == _buffer.Length ? _head : 0;
                for (int i = 0; i < _count; i++)
                {
                    int idx = (start + i) % _buffer.Length;
                    result.Add(_buffer[idx]);
                }
                return result;
            }
        }

        /// <summary>
        /// Removes all items from the buffer and resets the write cursor to zero.
        /// </summary>
        public void Clear()
        {
            lock (_lock)
            {
                Array.Clear(_buffer, 0, _buffer.Length);
                _head = 0;
                _count = 0;
            }
        }
    }
}
