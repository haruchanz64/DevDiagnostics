using System;
using System.Collections.Generic;

namespace Haru.Diagnostics.Console
{
    /// <summary>
    /// Bounded command input history supporting Up/Down navigation and consecutive duplicate suppression.
    /// </summary>
    public sealed class CommandHistory
    {
        private readonly List<string> _entries = new List<string>();
        private readonly int _maxEntries;
        private int _cursor = -1;

        /// <summary>
        /// Gets the number of stored command history entries.
        /// </summary>
        public int Count => _entries.Count;

        /// <summary>
        /// Gets a read-only chronological view of stored entries, with the oldest entry at index 0.
        /// </summary>
        public IReadOnlyList<string> Entries => _entries;

        /// <summary>
        /// Initializes a command history buffer with the given maximum entry count.
        /// </summary>
        /// <param name="maxEntries">Maximum number of entries to retain; must be greater than zero.</param>
        public CommandHistory(int maxEntries = 50)
        {
            if (maxEntries <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxEntries), "Max entries must be greater than zero.");
            }

            _maxEntries = maxEntries;
        }

        /// <summary>
        /// Appends a trimmed non-empty command line to history, skipping consecutive duplicates and evicting the oldest entry when full.
        /// Resets the navigation cursor back to the newest position.
        /// </summary>
        /// <param name="commandLine">Command line text to record.</param>
        public void Push(string commandLine)
        {
            if (string.IsNullOrWhiteSpace(commandLine))
            {
                return;
            }

            var trimmed = commandLine.Trim();
            if (_entries.Count == 0 || !string.Equals(_entries[_entries.Count - 1], trimmed, StringComparison.Ordinal))
            {
                _entries.Add(trimmed);
                if (_entries.Count > _maxEntries)
                {
                    _entries.RemoveAt(0);
                }
            }

            ResetNavigation();
        }

        /// <summary>
        /// Moves the history cursor backward to the previous older entry (clamped at the oldest entry).
        /// </summary>
        /// <returns>The selected history entry, or <c>null</c> when history is empty.</returns>
        public string NavigatePrevious()
        {
            if (_entries.Count == 0)
            {
                return null;
            }

            if (_cursor == -1)
            {
                _cursor = _entries.Count - 1;
            }
            else if (_cursor > 0)
            {
                _cursor--;
            }

            return _entries[_cursor];
        }

        /// <summary>
        /// Moves the history cursor forward toward newer entries.
        /// </summary>
        /// <returns>The next newer entry, or an empty string once navigation advances past the most recent entry.</returns>
        public string NavigateNext()
        {
            if (_entries.Count == 0 || _cursor == -1)
            {
                return string.Empty;
            }

            if (_cursor < _entries.Count - 1)
            {
                _cursor++;
                return _entries[_cursor];
            }

            _cursor = -1;
            return string.Empty;
        }

        /// <summary>
        /// Resets the navigation cursor so the next <see cref="NavigatePrevious"/> call starts from the most recent entry.
        /// </summary>
        public void ResetNavigation()
        {
            _cursor = -1;
        }

        /// <summary>
        /// Removes all stored entries and resets navigation state.
        /// </summary>
        public void Clear()
        {
            _entries.Clear();
            _cursor = -1;
        }
    }
}
