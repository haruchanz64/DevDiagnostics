using System;
using System.Collections;

namespace Haru.Diagnostics.BugReporting
{
    /// <summary>
    /// Immutable outcome reported by an <see cref="IBugReportTransport"/> after attempting to deliver a bug report.
    /// </summary>
    public sealed class TransportResult
    {
        /// <summary>Gets the display name of the transport that produced this result.</summary>
        public string TransportName { get; }
        /// <summary>Gets whether the report was delivered successfully.</summary>
        public bool Success { get; }
        /// <summary>Gets a status message, saved file path, HTTP code, or error description.</summary>
        public string Message { get; }

        /// <summary>
        /// Initializes a new <see cref="TransportResult"/>.
        /// </summary>
        /// <param name="transportName">Display name of the transport.</param>
        /// <param name="success"><c>true</c> if delivery succeeded; otherwise <c>false</c>.</param>
        /// <param name="message">Human-readable outcome or failure diagnostic message.</param>
        public TransportResult(string transportName, bool success, string message)
        {
            TransportName = transportName;
            Success = success;
            Message = message;
        }
    }

    /// <summary>
    /// Extension contract for delivering captured bug reports and their <c>.zip</c> bundles to custom
    /// destinations (such as Supabase Edge Functions, Jira, Linear, S3, or email relays).
    /// Register custom implementations with <see cref="BugReporter.RegisterTransport"/>.
    /// </summary>
    public interface IBugReportTransport
    {
        /// <summary>Gets the human-readable transport name shown in status messages and <see cref="TransportResult"/>.</summary>
        string Name { get; }
        /// <summary>Gets whether this transport has the required configuration (URLs, paths, or credentials) to run.</summary>
        bool IsConfigured { get; }
        /// <summary>
        /// Coroutine that delivers <paramref name="report"/> and optional <paramref name="zipBytes"/> asynchronously
        /// and reports its outcome via <paramref name="onComplete"/>.
        /// </summary>
        /// <param name="report">The captured bug report payload.</param>
        /// <param name="zipBytes">Pre-built <c>.zip</c> archive bytes created by <see cref="BugReportBundle.CreateZipBytes"/>.</param>
        /// <param name="onComplete">Callback invoked once delivery finishes with a <see cref="TransportResult"/>.</param>
        /// <returns>A Unity coroutine enumerator.</returns>
        IEnumerator SendAsync(BugReportData report, byte[] zipBytes, Action<TransportResult> onComplete);
    }
}
