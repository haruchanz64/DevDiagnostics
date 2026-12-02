using System;
using System.Collections.Generic;
using Haru.Diagnostics.BugReporting;
using Haru.Diagnostics.Console;
using UnityEngine;

namespace Haru.Diagnostics.Commands
{
    /// <summary>
    /// Built-in provider registering the <c>bugreport</c> command, bridging the Debug Console and the In-Game Bug Reporter.
    /// Supports opening the overlay (<c>bugreport</c>), pre-filling fields (<c>bugreport "Title" "Description"</c>),
    /// or immediately capturing and submitting a report (<c>bugreport --submit "Title" ["Description"]</c>).
    /// </summary>
    public sealed class BugReportCommand : IDebugCommandProvider
    {
        private readonly Action<string, string> _openHandler;
        private readonly Action<string, string> _submitHandler;

        /// <summary>
        /// Initializes a default <see cref="BugReportCommand"/> bound to the runtime <see cref="BugReporter"/> facade.
        /// </summary>
        public BugReportCommand()
            : this(DefaultOpen, DefaultSubmit)
        {
        }

        /// <summary>
        /// Initializes a <see cref="BugReportCommand"/> with custom open and submit handlers (useful for testing or custom pipelines).
        /// </summary>
        /// <param name="openHandler">Invoked with <c>(title, description)</c> when opening the interactive overlay.</param>
        /// <param name="submitHandler">Invoked with <c>(title, description)</c> when <c>--submit</c> / <c>-s</c> is specified.</param>
        public BugReportCommand(Action<string, string> openHandler, Action<string, string> submitHandler)
        {
            _openHandler = openHandler ?? DefaultOpen;
            _submitHandler = submitHandler ?? DefaultSubmit;
        }

        /// <inheritdoc/>
        public DebugCommandBase GetCommand()
        {
            return new BugReportExecutableCommand(_openHandler, _submitHandler);
        }

        private static void DefaultOpen(string title, string description)
        {
            if (Application.isPlaying)
            {
                BugReporter.Open(title, description);
                DevConsoleController.Instance?.LogOutput("[OK] Opening Bug Reporter overlay...");
            }
            else
            {
                Debug.Log($"[Haru.Diagnostics] 'bugreport' overlay is available in Play Mode. Use 'bugreport --submit \"Title\"' to save a local bundle in Edit Mode.");
            }
        }

        private static void DefaultSubmit(string title, string description)
        {
            if (Application.isPlaying)
            {
                BugReporter.QuickSubmit(title, description ?? string.Empty, onComplete: results =>
                {
                    if (results == null)
                        return;

                    foreach (TransportResult r in results)
                    {
                        DevConsoleController.Instance?.LogOutput(
                            $"{(r.Success ? "[OK]" : "[!]")} {r.TransportName}: {r.Message}");
                    }
                });
                DevConsoleController.Instance?.LogOutput($"[OK] Submitting bug report '{title}'...");
            }
            else
            {
                var report = new BugReportData
                {
                    reportId = Guid.NewGuid().ToString("N").Substring(0, 8),
                    createdAtUtc = DateTime.UtcNow.ToString("O"),
                    title = string.IsNullOrWhiteSpace(title) ? "Untitled Bug Report" : title.Trim(),
                    description = description ?? string.Empty,
                    severity = BugSeverity.Medium,
                    category = BugCategory.Gameplay,
                    device = DeviceSnapshot.CaptureCurrent(),
                    scene = SceneSnapshotCollector.Capture(),
                    console = DevConsoleController.CaptureConsoleSnapshot()
                };

                string savedPath = BugReportBundle.SaveZipToFile(report, null);
                Debug.Log($"[Haru.Diagnostics] Saved Edit Mode bug report bundle to: {savedPath}");
            }
        }

        private sealed class BugReportExecutableCommand : DebugCommandBase
        {
            private readonly Action<string, string> _openHandler;
            private readonly Action<string, string> _submitHandler;

            public BugReportExecutableCommand(Action<string, string> openHandler, Action<string, string> submitHandler)
                : base(
                    "bugreport",
                    "Opens the Bug Reporter overlay (optional title/description) or submits directly with --submit.",
                    "bugreport [--submit] [\"title\"] [\"description\"]")
            {
                _openHandler = openHandler;
                _submitHandler = submitHandler;
            }

            public override bool TryExecute(string[] args, out string error)
            {
                args ??= Array.Empty<string>();
                bool immediateSubmit = false;
                var positional = new List<string>(args.Length);

                for (int i = 0; i < args.Length; i++)
                {
                    string token = args[i];
                    if (string.Equals(token, "--submit", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(token, "-s", StringComparison.OrdinalIgnoreCase))
                    {
                        immediateSubmit = true;
                        continue;
                    }

                    positional.Add(token);
                }

                string title = positional.Count > 0 ? positional[0] : null;
                string description = positional.Count > 1
                    ? string.Join(" ", positional.GetRange(1, positional.Count - 1))
                    : null;

                if (immediateSubmit)
                {
                    if (string.IsNullOrWhiteSpace(title))
                    {
                        error = $"--submit requires a report title. Usage: {commandFormat}";
                        return false;
                    }

                    _submitHandler.Invoke(title, description ?? string.Empty);
                    error = null;
                    return true;
                }

                _openHandler.Invoke(title, description);
                error = null;
                return true;
            }
        }
    }
}
