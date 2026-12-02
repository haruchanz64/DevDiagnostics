using System;
using System.IO;
using UnityEngine;

namespace Haru.Diagnostics.BugReporting
{
    /// <summary>
    /// Configuration asset controlling Haru.Diagnostics bug reporter bootstrap behavior, hotkeys,
    /// capture ring-buffer capacities, local zip export, and remote transport settings.
    /// Place an asset named <c>BugReporterConfig</c> inside any <c>Resources/</c> folder for automatic loading on play.
    /// </summary>
    [CreateAssetMenu(fileName = "BugReporterConfig", menuName = "Haru/Diagnostics/Bug Reporter Config")]
    public sealed class BugReporterConfig : ScriptableObject
    {
        /// <summary>When <c>true</c>, <see cref="BugReporter"/> initializes automatically after scene load.</summary>
        [Header("Activation")]
        public bool autoInitializeOnPlay = true;
        /// <summary>Keyboard shortcut that toggles the in-game bug reporter overlay; set to <see cref="KeyCode.None"/> to disable.</summary>
        public KeyCode toggleHotkey = KeyCode.F9;
        /// <summary>When <c>true</c>, sets <see cref="Time.timeScale"/> to <c>0</c> while the bug reporter overlay is open and restores it on close.</summary>
        public bool pauseGameWhileOpen = true;
        /// <summary>When <c>true</c>, unlocks and shows the mouse cursor while the bug reporter overlay is open and restores prior cursor state on close.</summary>
        public bool unlockCursorWhileOpen = true;

        /// <summary>When <c>true</c>, automatically spawns a persistent <c>DevConsoleController</c> in Editor/Development builds if none exists in the scene.</summary>
        [Header("Debug Console Integration")]
        public bool autoInitializeConsoleOnPlay = true;
        /// <summary>Default keyboard shortcut that toggles the in-game debug console overlay (default <see cref="KeyCode.BackQuote"/>).</summary>
        public KeyCode consoleToggleHotkey = KeyCode.BackQuote;
        /// <summary>When <c>true</c>, automatically attaches recent debug console command history and output lines to captured bug reports.</summary>
        public bool attachConsoleHistoryByDefault = true;

        /// <summary>Maximum number of console log entries retained in the rolling log buffer (minimum 16).</summary>
        [Header("Repro Capture Buffers")]
        [Min(16)] public int logBufferCapacity = 500;
        /// <summary>Maximum number of input breadcrumbs retained in the rolling input buffer (minimum 16).</summary>
        [Min(16)] public int inputBufferCapacity = 250;
        /// <summary>Number of frames included in rolling average and minimum FPS calculations (minimum 10).</summary>
        [Min(10)] public int performanceSampleWindow = 120;
        /// <summary>Maximum number of active scene root GameObjects recorded in a scene snapshot (minimum 8).</summary>
        [Min(8)] public int maxSceneRootObjects = 64;

        /// <summary>When <c>true</c>, saves each submitted report as a local <c>.zip</c> archive via <see cref="LocalZipTransport"/>.</summary>
        [Header("Local Zip Export")]
        public bool enableLocalZipExport = true;
        /// <summary>Optional custom directory path for saved <c>.zip</c> bundles; leave blank to default to <c>Application.persistentDataPath/BugReports</c>.</summary>
        [Tooltip("Leave blank to use Application.persistentDataPath/BugReports")]
        public string customOutputDirectory = string.Empty;

        /// <summary>When <c>true</c>, submits reports to <see cref="webhookUrl"/> via <see cref="WebhookTransport"/>.</summary>
        [Header("Webhook Transport (Discord / Generic / Supabase)")]
        public bool enableWebhook = false;
        /// <summary>Target HTTP POST endpoint URL for Discord webhooks or custom JSON/multipart receivers.</summary>
        public string webhookUrl = string.Empty;
        /// <summary>When <c>true</c>, uploads the <c>.zip</c> bundle alongside <c>payload_json</c> using multipart/form-data.</summary>
        public bool webhookAttachZip = true;
        /// <summary>Optional environment variable name holding a Bearer token sent in the <c>Authorization</c> header.</summary>
        [Tooltip("Optional environment variable name holding a Bearer token (avoids committing secrets).")]
        public string webhookBearerTokenEnvVar = string.Empty;

        /// <summary>When <c>true</c>, creates a GitHub issue on submission via <see cref="GitHubIssuesTransport"/>.</summary>
        [Header("GitHub Issues Transport")]
        public bool enableGitHubIssues = false;
        /// <summary>GitHub repository owner (user or organization login).</summary>
        public string githubOwner = string.Empty;
        /// <summary>GitHub repository name.</summary>
        public string githubRepo = string.Empty;
        /// <summary>Environment variable name storing the GitHub Personal Access Token.</summary>
        [Tooltip("Environment variable name holding a GitHub Personal Access Token.")]
        public string githubTokenEnvVar = "GITHUB_BUG_REPORTER_TOKEN";

        /// <summary>When <c>true</c>, creates a Trello card on submission via <see cref="TrelloCardTransport"/>.</summary>
        [Header("Trello Transport")]
        public bool enableTrello = false;
        /// <summary>Target Trello list identifier where newly created cards are placed.</summary>
        public string trelloListId = string.Empty;
        /// <summary>Environment variable name storing the Trello API key.</summary>
        [Tooltip("Environment variable names for Trello API key & token.")]
        public string trelloApiKeyEnvVar = "TRELLO_API_KEY";
        /// <summary>Environment variable name storing the Trello API token.</summary>
        public string trelloTokenEnvVar = "TRELLO_TOKEN";

        /// <summary>
        /// Returns <see cref="customOutputDirectory"/> when non-empty, or <c>Application.persistentDataPath/BugReports</c> otherwise.
        /// </summary>
        /// <returns>The resolved local output folder path for <c>.zip</c> bundles.</returns>
        public string GetEffectiveOutputDirectory()
        {
            return string.IsNullOrWhiteSpace(customOutputDirectory)
                ? Path.Combine(Application.persistentDataPath, "BugReports")
                : customOutputDirectory;
        }

        /// <summary>
        /// Reads a secret token from the process environment by variable name without storing credentials in asset files.
        /// </summary>
        /// <param name="envVarName">Name of the environment variable to query; whitespace is trimmed.</param>
        /// <returns>The environment variable value, or <see cref="string.Empty"/> if unset or blank.</returns>
        public static string ReadEnvSecret(string envVarName)
        {
            if (string.IsNullOrWhiteSpace(envVarName))
                return string.Empty;
            return Environment.GetEnvironmentVariable(envVarName.Trim()) ?? string.Empty;
        }
    }
}
