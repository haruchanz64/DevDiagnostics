using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Haru.Diagnostics.BugReporting
{
    /// <summary>
    /// <see cref="IBugReportTransport"/> that writes the packaged <c>.zip</c> bug report bundle to a local filesystem directory.
    /// </summary>
    public sealed class LocalZipTransport : IBugReportTransport
    {
        private readonly string _outputDirectory;

        /// <inheritdoc/>
        public string Name => "Local Zip";
        /// <inheritdoc/>
        public bool IsConfigured => true;

        /// <summary>
        /// Initializes a new <see cref="LocalZipTransport"/> targeting the given directory.
        /// </summary>
        /// <param name="outputDirectory">Destination folder path; defaults to <c>Application.persistentDataPath/BugReports</c> when null or whitespace.</param>
        public LocalZipTransport(string outputDirectory = null)
        {
            _outputDirectory = string.IsNullOrWhiteSpace(outputDirectory)
                ? Path.Combine(Application.persistentDataPath, "BugReports")
                : outputDirectory;
        }

        /// <inheritdoc/>
        public IEnumerator SendAsync(BugReportData report, byte[] zipBytes, Action<TransportResult> onComplete)
        {
            try
            {
                string savedPath = BugReportBundle.SaveZipToFile(report, _outputDirectory, zipBytes);
                onComplete?.Invoke(new TransportResult(Name, true, $"Saved to {savedPath}"));
            }
            catch (Exception ex)
            {
                onComplete?.Invoke(new TransportResult(Name, false, $"Failed to write zip: {ex.Message}"));
            }

            yield break;
        }
    }
}
