using System;
using System.Collections.Generic;
using UnityEngine;

namespace Haru.Diagnostics.BugReporting
{
    /// <summary>
    /// Thread-safe listener for <see cref="Application.logMessageReceivedThreaded"/> that stores recent
    /// Unity console messages and stack traces in a fixed-capacity <see cref="RingBuffer{T}"/>.
    /// </summary>
    public sealed class LogCaptureService : IDisposable
    {
        private readonly RingBuffer<LogEntry> _buffer;
        private readonly DateTime _startTimeUtc;
        private bool _isListening;

        /// <summary>
        /// Initializes a new <see cref="LogCaptureService"/> with the specified rolling buffer capacity.
        /// Call <see cref="Start"/> to begin listening to Unity log callbacks.
        /// </summary>
        /// <param name="capacity">Maximum log entries retained; clamped to a minimum of <c>16</c>.</param>
        public LogCaptureService(int capacity = 500)
        {
            _buffer = new RingBuffer<LogEntry>(Math.Max(16, capacity));
            _startTimeUtc = DateTime.UtcNow;
        }

        /// <summary>
        /// Subscribes to <see cref="Application.logMessageReceivedThreaded"/> if not already listening.
        /// </summary>
        public void Start()
        {
            if (_isListening)
                return;

            Application.logMessageReceivedThreaded += HandleLog;
            _isListening = true;
        }

        /// <summary>
        /// Unsubscribes from <see cref="Application.logMessageReceivedThreaded"/> if currently listening.
        /// </summary>
        public void Stop()
        {
            if (!_isListening)
                return;

            Application.logMessageReceivedThreaded -= HandleLog;
            _isListening = false;
        }

        /// <summary>
        /// Inserts a synthetic log entry directly into the buffer without emitting it to the Unity Console.
        /// </summary>
        /// <param name="message">Log message body.</param>
        /// <param name="stackTrace">Optional stack trace string.</param>
        /// <param name="type">Unity log severity type.</param>
        public void RecordManual(string message, string stackTrace = "", LogType type = LogType.Log)
        {
            HandleLog(message, stackTrace, type);
        }

        /// <summary>
        /// Returns a chronological snapshot of all currently buffered log entries from oldest to newest.
        /// </summary>
        /// <returns>A newly allocated list of captured <see cref="LogEntry"/> records.</returns>
        public List<LogEntry> GetSnapshot() => _buffer.Snapshot();

        /// <summary>
        /// Removes all buffered log entries.
        /// </summary>
        public void Clear() => _buffer.Clear();

        /// <summary>
        /// Appends a received Unity log callback to the thread-safe ring buffer with UTC and elapsed timestamps.
        /// </summary>
        private void HandleLog(string condition, string stackTrace, LogType type)
        {
            DateTime now = DateTime.UtcNow;
            _buffer.Add(new LogEntry
            {
                timestampUtc = now.ToString("O"),
                elapsedSeconds = (float)(now - _startTimeUtc).TotalSeconds,
                logType = type.ToString(),
                message = condition ?? string.Empty,
                stackTrace = stackTrace ?? string.Empty
            });
        }

        /// <inheritdoc/>
        public void Dispose() => Stop();
    }
}
