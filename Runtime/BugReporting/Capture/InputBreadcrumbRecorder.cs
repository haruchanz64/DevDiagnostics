using System;
using System.Collections.Generic;
using UnityEngine;

namespace Haru.Diagnostics.BugReporting
{
    /// <summary>
    /// Records timestamped player input breadcrumbs into a fixed-capacity <see cref="RingBuffer{T}"/>
    /// for reproduction timelines in captured bug reports.
    /// </summary>
    public sealed class InputBreadcrumbRecorder
    {
        private readonly RingBuffer<InputBreadcrumb> _buffer;
        private readonly DateTime _startTimeUtc;

        /// <summary>
        /// Initializes a new <see cref="InputBreadcrumbRecorder"/> with the specified rolling buffer capacity.
        /// </summary>
        /// <param name="capacity">Maximum breadcrumbs retained; clamped to a minimum of <c>16</c>.</param>
        public InputBreadcrumbRecorder(int capacity = 250)
        {
            _buffer = new RingBuffer<InputBreadcrumb>(Math.Max(16, capacity));
            _startTimeUtc = DateTime.UtcNow;
        }

        /// <summary>
        /// Appends a single timestamped input event to the rolling breadcrumb buffer.
        /// </summary>
        /// <param name="device">Device name (for example, <c>"Keyboard"</c> or <c>"Mouse"</c>); coerced to empty string when <c>null</c>.</param>
        /// <param name="control">Control or key identifier; coerced to empty string when <c>null</c>.</param>
        /// <param name="action">Action label (for example, <c>"Pressed"</c>); coerced to empty string when <c>null</c>.</param>
        /// <param name="value">Optional formatted value or pointer position; coerced to empty string when <c>null</c>.</param>
        public void Record(string device, string control, string action, string value = "")
        {
            DateTime now = DateTime.UtcNow;
            _buffer.Add(new InputBreadcrumb
            {
                timestampUtc = now.ToString("O"),
                elapsedSeconds = (float)(now - _startTimeUtc).TotalSeconds,
                device = device ?? string.Empty,
                control = control ?? string.Empty,
                action = action ?? string.Empty,
                value = value ?? string.Empty
            });
        }

        /// <summary>
        /// Returns a chronological snapshot of all currently buffered input breadcrumbs from oldest to newest.
        /// </summary>
        /// <returns>A newly allocated list of recorded <see cref="InputBreadcrumb"/> entries.</returns>
        public List<InputBreadcrumb> GetSnapshot() => _buffer.Snapshot();

        /// <summary>
        /// Discards all buffered input breadcrumbs.
        /// </summary>
        public void Clear() => _buffer.Clear();

#if ENABLE_LEGACY_INPUT_MANAGER
        private static readonly KeyCode[] TrackedLegacyKeys =
        {
            KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D,
            KeyCode.UpArrow, KeyCode.DownArrow, KeyCode.LeftArrow, KeyCode.RightArrow,
            KeyCode.Space, KeyCode.Escape, KeyCode.Return, KeyCode.Tab,
            KeyCode.E, KeyCode.F, KeyCode.Q, KeyCode.R, KeyCode.LeftShift, KeyCode.LeftControl
        };

        /// <summary>
        /// Polls a fixed set of common Legacy Input Manager keys and left/right mouse clicks for the current frame.
        /// Compiled only when <c>ENABLE_LEGACY_INPUT_MANAGER</c> is active.
        /// </summary>
        public void PollLegacyInput()
        {
            for (int i = 0; i < TrackedLegacyKeys.Length; i++)
            {
                KeyCode key = TrackedLegacyKeys[i];
                if (Input.GetKeyDown(key))
                    Record("Keyboard", key.ToString(), "Pressed", "1");
            }

            if (Input.GetMouseButtonDown(0))
                Record("Mouse", "LeftButton", "Pressed", Input.mousePosition.ToString("F0"));
            if (Input.GetMouseButtonDown(1))
                Record("Mouse", "RightButton", "Pressed", Input.mousePosition.ToString("F0"));
        }
#endif
    }
}
