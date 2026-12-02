using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace Haru.Diagnostics.BugReporting
{
    /// <summary>
    /// <see cref="IBugReportTransport"/> that creates a Trello card containing the Markdown bug summary
    /// in a specified Trello list via the Trello REST API.
    /// </summary>
    public sealed class TrelloCardTransport : IBugReportTransport
    {
        private readonly string _apiKey;
        private readonly string _token;
        private readonly string _listId;

        /// <inheritdoc/>
        public string Name => "Trello";
        /// <inheritdoc/>
        public bool IsConfigured =>
            !string.IsNullOrWhiteSpace(_apiKey) &&
            !string.IsNullOrWhiteSpace(_token) &&
            !string.IsNullOrWhiteSpace(_listId);

        /// <summary>
        /// Initializes a new <see cref="TrelloCardTransport"/> with API credentials and a destination list.
        /// </summary>
        /// <param name="apiKey">Trello REST API key.</param>
        /// <param name="token">Trello authorization token.</param>
        /// <param name="listId">Target Trello list ID where new cards are created.</param>
        public TrelloCardTransport(string apiKey, string token, string listId)
        {
            _apiKey = apiKey;
            _token = token;
            _listId = listId;
        }

        /// <inheritdoc/>
        public IEnumerator SendAsync(BugReportData report, byte[] zipBytes, Action<TransportResult> onComplete)
        {
            if (!IsConfigured)
            {
                onComplete?.Invoke(new TransportResult(Name, false, "Trello API key, token, or listId is missing."));
                yield break;
            }

            string url = $"https://api.trello.com/1/cards?key={UnityWebRequest.EscapeURL(_apiKey)}&token={UnityWebRequest.EscapeURL(_token)}";
            var form = new WWWForm();
            form.AddField("idList", _listId);
            form.AddField("name", $"[{report.severity}][{report.category}] {report.title}");
            form.AddField("desc", BugReportBundle.BuildMarkdownSummary(report));

            using UnityWebRequest request = UnityWebRequest.Post(url, form);
            yield return request.SendWebRequest();

            bool ok = request.result == UnityWebRequest.Result.Success;
            string msg = ok
                ? $"Trello card created (HTTP {request.responseCode})"
                : $"HTTP {request.responseCode}: {request.error}";
            onComplete?.Invoke(new TransportResult(Name, ok, msg));
        }
    }
}
