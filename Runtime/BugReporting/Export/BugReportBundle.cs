using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace Haru.Diagnostics.BugReporting
{
    /// <summary>
    /// Packs and unpacks <see cref="BugReportData"/> into a portable, zero-dependency <c>.zip</c> bundle
    /// containing <c>report.json</c>, <c>console.log</c>, <c>inputs.json</c>, optional <c>scene.json</c>,
    /// optional <c>context.json</c>, optional <c>console_history.txt</c>, optional <c>console_history.json</c>,
    /// and optional <c>screenshot.png</c>.
    /// </summary>
    public static class BugReportBundle
    {
        /// <summary>
        /// Serializes <paramref name="report"/> into an in-memory <c>.zip</c> archive byte array.
        /// </summary>
        /// <param name="report">The bug report payload to archive; must not be <c>null</c>.</param>
        /// <returns>The encoded <c>.zip</c> file bytes.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="report"/> is <c>null</c>.</exception>
        public static byte[] CreateZipBytes(BugReportData report)
        {
            if (report == null)
                throw new ArgumentNullException(nameof(report));

            using var ms = new MemoryStream();
            using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            {
                AddTextEntry(zip, "report.json", JsonUtility.ToJson(report, prettyPrint: true));
                AddTextEntry(zip, "console.log", FormatConsoleLog(report.logs));
                AddTextEntry(zip, "inputs.json", JsonUtility.ToJson(new InputListWrapper { inputs = report.inputs ?? new List<InputBreadcrumb>() }, prettyPrint: true));

                if (report.scene != null)
                    AddTextEntry(zip, "scene.json", JsonUtility.ToJson(report.scene, prettyPrint: true));

                if (report.customContext != null && report.customContext.Count > 0)
                    AddTextEntry(zip, "context.json", JsonUtility.ToJson(new ContextListWrapper { sections = report.customContext }, prettyPrint: true));

                if (report.console != null && report.console.HasEntries)
                {
                    AddTextEntry(zip, "console_history.txt", FormatConsoleHistory(report.console));
                    AddTextEntry(zip, "console_history.json", JsonUtility.ToJson(report.console, prettyPrint: true));
                }

                if (report.screenshotPng != null && report.screenshotPng.Length > 0)
                    AddBinaryEntry(zip, "screenshot.png", report.screenshotPng);
            }

            return ms.ToArray();
        }

        /// <summary>
        /// Writes a bug report <c>.zip</c> bundle to disk under <paramref name="directoryPath"/> using a UTC-timestamped, sanitized filename.
        /// Creates the output directory if it does not exist.
        /// </summary>
        /// <param name="report">The bug report metadata used for naming and packaging.</param>
        /// <param name="directoryPath">Destination directory path; defaults to <c>Application.persistentDataPath/BugReports</c> when blank.</param>
        /// <param name="prebuiltZipBytes">Optional pre-encoded zip bytes to avoid re-compressing the archive.</param>
        /// <returns>The full path of the written <c>.zip</c> file.</returns>
        public static string SaveZipToFile(BugReportData report, string directoryPath, byte[] prebuiltZipBytes = null)
        {
            if (string.IsNullOrWhiteSpace(directoryPath))
                directoryPath = Path.Combine(Application.persistentDataPath, "BugReports");

            Directory.CreateDirectory(directoryPath);
            string safeId = SanitizeFileSegment(string.IsNullOrWhiteSpace(report.reportId) ? Guid.NewGuid().ToString("N").Substring(0, 8) : report.reportId);
            string safeTitle = SanitizeFileSegment(string.IsNullOrWhiteSpace(report.title) ? "BugReport" : report.title);
            if (safeTitle.Length > 32)
                safeTitle = safeTitle.Substring(0, 32);

            string fileName = $"{DateTime.UtcNow:yyyyMMdd_HHmmss}_{safeTitle}_{safeId}.zip";
            string fullPath = Path.Combine(directoryPath, fileName);

            byte[] bytes = prebuiltZipBytes ?? CreateZipBytes(report);
            File.WriteAllBytes(fullPath, bytes);
            return fullPath;
        }

        /// <summary>
        /// Reads and deserializes a <see cref="BugReportData"/> payload and optional <c>screenshot.png</c> from a <c>.zip</c> file on disk.
        /// </summary>
        /// <param name="zipFilePath">Path to an existing <c>.zip</c> bug report bundle.</param>
        /// <returns>The reconstructed <see cref="BugReportData"/> instance.</returns>
        /// <exception cref="FileNotFoundException">Thrown when <paramref name="zipFilePath"/> is empty or does not exist.</exception>
        public static BugReportData LoadFromZipFile(string zipFilePath)
        {
            if (string.IsNullOrEmpty(zipFilePath) || !File.Exists(zipFilePath))
                throw new FileNotFoundException($"Bug report bundle not found: {zipFilePath}", zipFilePath);

            return LoadFromZipBytes(File.ReadAllBytes(zipFilePath));
        }

        /// <summary>
        /// Deserializes a <see cref="BugReportData"/> payload and optional <c>screenshot.png</c> from raw <c>.zip</c> bytes.
        /// </summary>
        /// <param name="zipBytes">Raw bytes of a valid bug report <c>.zip</c> archive.</param>
        /// <returns>The reconstructed <see cref="BugReportData"/> instance.</returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="zipBytes"/> is <c>null</c> or empty.</exception>
        /// <exception cref="InvalidDataException">Thrown when <c>report.json</c> is missing from the archive.</exception>
        public static BugReportData LoadFromZipBytes(byte[] zipBytes)
        {
            if (zipBytes == null || zipBytes.Length == 0)
                throw new ArgumentException("Zip bytes cannot be null or empty.", nameof(zipBytes));

            using var ms = new MemoryStream(zipBytes);
            using var zip = new ZipArchive(ms, ZipArchiveMode.Read);

            string reportJson = ReadTextEntry(zip, "report.json");
            if (string.IsNullOrEmpty(reportJson))
                throw new InvalidDataException("Invalid bug report bundle: missing report.json.");

            BugReportData report = JsonUtility.FromJson<BugReportData>(reportJson);
            report.screenshotPng = ReadBinaryEntry(zip, "screenshot.png");

            if (report.console == null || !report.console.HasEntries)
            {
                string consoleJson = ReadTextEntry(zip, "console_history.json");
                if (!string.IsNullOrEmpty(consoleJson))
                {
                    report.console = JsonUtility.FromJson<ConsoleSnapshot>(consoleJson);
                }
            }

            return report;
        }

        /// <summary>
        /// Formats a human-readable Markdown summary of <paramref name="report"/> suitable for issue trackers,
        /// chat webhooks, or clipboard export.
        /// </summary>
        /// <param name="report">The report data to format.</param>
        /// <returns>A multi-section Markdown string summarizing metadata, environment, performance, scene, context, console history, and counts.</returns>
        public static string BuildMarkdownSummary(BugReportData report)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"## [{report.severity}] {report.title}");
            sb.AppendLine($"- **Report ID:** `{report.reportId}`");
            sb.AppendLine($"- **Category:** {report.category}");
            sb.AppendLine($"- **Created (UTC):** {report.createdAtUtc}");
            sb.AppendLine();

            if (!string.IsNullOrWhiteSpace(report.description))
            {
                sb.AppendLine("### Description");
                sb.AppendLine(report.description.Trim());
                sb.AppendLine();
            }

            if (report.device != null)
            {
                sb.AppendLine("### Environment");
                sb.AppendLine($"- **App:** {report.device.productName} v{report.device.applicationVersion} (Unity {report.device.unityVersion})");
                sb.AppendLine($"- **Platform:** {report.device.platform} | {report.device.operatingSystem}");
                sb.AppendLine($"- **Device:** {report.device.deviceModel} | {report.device.processorType} ({report.device.systemMemoryMb} MB RAM)");
                sb.AppendLine($"- **GPU:** {report.device.graphicsDeviceName} ({report.device.graphicsMemoryMb} MB VRAM) | {report.device.screenResolution}");
                sb.AppendLine();
            }

            if (report.performance != null)
            {
                sb.AppendLine("### Performance");
                sb.AppendLine($"- **FPS:** {report.performance.currentFps} (avg {report.performance.averageFps}, min {report.performance.minFps}) | Frame: {report.performance.frameTimeMs} ms");
                sb.AppendLine($"- **Memory:** {report.performance.totalAllocatedMemoryMb} MB total / {report.performance.monoUsedMemoryMb} MB Mono");
                sb.AppendLine();
            }

            if (report.scene != null)
            {
                sb.AppendLine("### Scene");
                sb.AppendLine($"- **Active Scene:** `{report.scene.activeSceneName}` | Camera: `{report.scene.mainCameraPosition}`");
                sb.AppendLine();
            }

            if (report.customContext != null && report.customContext.Count > 0)
            {
                sb.AppendLine("### Custom Context");
                foreach (ContextSection section in report.customContext)
                {
                    sb.AppendLine($"**{section.sectionName}**");
                    foreach (KeyValueEntry kv in section.entries)
                        sb.AppendLine($"- `{kv.key}`: {kv.value}");
                }
                sb.AppendLine();
            }

            if (report.console != null && report.console.HasEntries)
            {
                sb.AppendLine("### Dev Console History");
                if (report.console.commandHistory != null && report.console.commandHistory.Count > 0)
                {
                    int start = Math.Max(0, report.console.commandHistory.Count - 10);
                    for (int i = start; i < report.console.commandHistory.Count; i++)
                        sb.AppendLine($"- `{report.console.commandHistory[i]}`");
                }
                else
                {
                    sb.AppendLine($"- **Output Lines:** {report.console.outputLines?.Count ?? 0}");
                }
                sb.AppendLine();
            }

            bool hasDiagnostics =
                (report.logs != null && report.logs.Count > 0) ||
                (report.inputs != null && report.inputs.Count > 0) ||
                (report.console != null && report.console.HasEntries);

            if (hasDiagnostics)
            {
                int errorCount = 0;
                if (report.logs != null)
                {
                    foreach (LogEntry l in report.logs)
                        if (l.logType == "Error" || l.logType == "Exception" || l.logType == "Assert")
                            errorCount++;
                }

                sb.AppendLine("### Diagnostics");
                sb.AppendLine($"- **Captured Logs:** {report.logs?.Count ?? 0} ({errorCount} errors/exceptions)");
                sb.AppendLine($"- **Recorded Inputs:** {report.inputs?.Count ?? 0}");
                sb.AppendLine($"- **Console Commands:** {report.console?.commandHistory?.Count ?? 0} | **Console Output Lines:** {report.console?.outputLines?.Count ?? 0}");
            }

            return sb.ToString();
        }

        /// <summary>
        /// Formats captured log entries and optional stack traces into plain text for <c>console.log</c>.
        /// </summary>
        private static string FormatConsoleLog(List<LogEntry> logs)
        {
            var sb = new StringBuilder();
            if (logs == null)
                return string.Empty;

            foreach (LogEntry entry in logs)
            {
                sb.AppendLine($"[{entry.timestampUtc}] [{entry.elapsedSeconds:F2}s] [{entry.logType}] {entry.message}");
                if (!string.IsNullOrWhiteSpace(entry.stackTrace))
                    sb.AppendLine(entry.stackTrace.TrimEnd());
            }
            return sb.ToString();
        }

        /// <summary>
        /// Formats developer console command history and output buffer into plain text for <c>console_history.txt</c>.
        /// </summary>
        private static string FormatConsoleHistory(ConsoleSnapshot console)
        {
            var sb = new StringBuilder();
            if (console == null)
                return string.Empty;

            sb.AppendLine("=== Command History ===");
            if (console.commandHistory != null && console.commandHistory.Count > 0)
            {
                for (int i = 0; i < console.commandHistory.Count; i++)
                    sb.AppendLine($"{i + 1}. {console.commandHistory[i]}");
            }
            else
            {
                sb.AppendLine("(none)");
            }

            sb.AppendLine();
            sb.AppendLine("=== Console Output ===");
            if (console.outputLines != null && console.outputLines.Count > 0)
            {
                for (int i = 0; i < console.outputLines.Count; i++)
                    sb.AppendLine(console.outputLines[i]);
            }
            else
            {
                sb.AppendLine("(none)");
            }

            return sb.ToString();
        }

        /// <summary>
        /// Writes a UTF-8 (no BOM) compressed text entry into the target zip archive.
        /// </summary>
        private static void AddTextEntry(ZipArchive zip, string name, string content)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name, System.IO.Compression.CompressionLevel.Optimal);
            using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            writer.Write(content ?? string.Empty);
        }

        /// <summary>
        /// Writes an uncompressed binary entry (such as already-compressed PNG data) into the target zip archive.
        /// </summary>
        private static void AddBinaryEntry(ZipArchive zip, string name, byte[] data)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name, System.IO.Compression.CompressionLevel.NoCompression);
            using Stream s = entry.Open();
            s.Write(data, 0, data.Length);
        }

        /// <summary>
        /// Reads a UTF-8 text entry from <paramref name="zip"/>, or returns <c>null</c> if the entry is absent.
        /// </summary>
        private static string ReadTextEntry(ZipArchive zip, string name)
        {
            ZipArchiveEntry entry = zip.GetEntry(name);
            if (entry == null)
                return null;
            using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
            return reader.ReadToEnd();
        }

        /// <summary>
        /// Reads raw bytes from a named archive entry, or returns <c>null</c> if the entry is absent.
        /// </summary>
        private static byte[] ReadBinaryEntry(ZipArchive zip, string name)
        {
            ZipArchiveEntry entry = zip.GetEntry(name);
            if (entry == null)
                return null;
            using var ms = new MemoryStream();
            using Stream s = entry.Open();
            s.CopyTo(ms);
            return ms.ToArray();
        }

        /// <summary>
        /// Replaces whitespace and OS-invalid filename characters with underscores, returning <c>"Report"</c> when empty.
        /// </summary>
        private static string SanitizeFileSegment(string value)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(value.Length);
            foreach (char ch in value.Trim())
            {
                bool bad = Array.IndexOf(invalid, ch) >= 0 || char.IsWhiteSpace(ch);
                sb.Append(bad ? '_' : ch);
            }
            string res = sb.ToString().Trim('_');
            return string.IsNullOrEmpty(res) ? "Report" : res;
        }
    }
}
