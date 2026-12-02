using System;
using System.Collections;
using System.Collections.Generic;
using Haru.Diagnostics.Console;
using UnityEngine;

namespace Haru.Diagnostics.BugReporting
{
    /// <summary>
    /// Central runtime facade for the Haru.Diagnostics In-Game Bug Reporter and Repro Capture system.
    /// Always active in Editor, Development, and Release builds.
    /// Call <see cref="Open"/> from any UI button or the <c>bugreport</c> debug console command,
    /// or press the configured hotkey (default <see cref="KeyCode.F9"/>).
    /// </summary>
    public sealed class BugReporter : MonoBehaviour
    {
        private static BugReporter _instance;
        private static readonly List<IBugContextProvider> ContextProviders = new List<IBugContextProvider>();
        private static readonly List<IBugReportTransport> CustomTransports = new List<IBugReportTransport>();

        private BugReporterConfig _config;
        private LogCaptureService _logCapture;
        private InputBreadcrumbRecorder _inputRecorder;
        private PerformanceSampler _perfSampler;
        private BugReporterOverlay _overlay;

        private bool _isCapturingScreenshot;
        private float _previousTimeScale = 1f;
        private CursorLockMode _previousCursorLock;
        private bool _previousCursorVisible;

        /// <summary>
        /// Gets the active singleton instance, or <c>null</c> if the bug reporter has not been initialized yet.
        /// </summary>
        public static BugReporter Instance => _instance;

        /// <summary>
        /// Gets whether the in-game bug reporter overlay is currently visible.
        /// </summary>
        public static bool IsOpen => _instance != null && _instance._overlay != null && _instance._overlay.IsVisible;

        /// <summary>
        /// Gets the active <see cref="BugReporterConfig"/> in use by the singleton instance, or <c>null</c> before initialization.
        /// </summary>
        public static BugReporterConfig ActiveConfig => _instance != null ? _instance._config : null;

        /// <summary>
        /// Raised immediately after <see cref="BuildReport"/> constructs a <see cref="BugReportData"/> snapshot.
        /// </summary>
        public static event Action<BugReportData> OnReportCaptured;

        /// <summary>
        /// Raised after <see cref="SubmitReport"/> finishes invoking all configured transports with their results.
        /// </summary>
        public static event Action<List<TransportResult>> OnReportSubmitted;

        /// <summary>
        /// Resets static state on subsystem registration so Enter Play Mode without Domain Reload starts cleanly.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            ContextProviders.Clear();
            CustomTransports.Clear();
            OnReportCaptured = null;
            OnReportSubmitted = null;
        }

        /// <summary>
        /// Automatically loads <c>Resources/BugReporterConfig</c> after scene load and initializes the reporter unless disabled by config.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (_instance != null)
                return;

            BugReporterConfig config = Resources.Load<BugReporterConfig>("BugReporterConfig");
            if (config != null && !config.autoInitializeOnPlay)
                return;

            Initialize(config);
        }

        /// <summary>
        /// Creates and initializes the persistent <see cref="BugReporter"/> singleton if one does not already exist.
        /// </summary>
        /// <param name="config">Optional configuration asset; when <c>null</c>, a runtime default <see cref="BugReporterConfig"/> instance is created.</param>
        /// <returns>The existing or newly created <see cref="BugReporter"/> singleton.</returns>
        public static BugReporter Initialize(BugReporterConfig config = null)
        {
            if (_instance != null)
                return _instance;

            var go = new GameObject("[Haru.Diagnostics.BugReporter]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<BugReporter>();
            _instance.Setup(config);
            return _instance;
        }

        /// <summary>
        /// Initializes capture services, ring buffers, and the runtime overlay using the supplied or default configuration.
        /// </summary>
        private void Setup(BugReporterConfig config)
        {
            _config = config != null ? config : ScriptableObject.CreateInstance<BugReporterConfig>();
            _logCapture = new LogCaptureService(_config.logBufferCapacity);
            _logCapture.Start();

            _inputRecorder = new InputBreadcrumbRecorder(_config.inputBufferCapacity);
            _perfSampler = new PerformanceSampler(_config.performanceSampleWindow);
            _overlay = new BugReporterOverlay(this);
        }

        /// <summary>
        /// Registers a custom <see cref="IBugContextProvider"/> so its key-value data is attached to future reports.
        /// Duplicate or <c>null</c> registrations are ignored.
        /// </summary>
        /// <param name="provider">The context provider to add.</param>
        public static void RegisterContextProvider(IBugContextProvider provider)
        {
            if (provider != null && !ContextProviders.Contains(provider))
                ContextProviders.Add(provider);
        }

        /// <summary>
        /// Unregisters a previously registered <see cref="IBugContextProvider"/>.
        /// </summary>
        /// <param name="provider">The context provider to remove.</param>
        public static void UnregisterContextProvider(IBugContextProvider provider)
        {
            ContextProviders.Remove(provider);
        }

        /// <summary>
        /// Registers a custom <see cref="IBugReportTransport"/> to run alongside config-enabled built-in transports on submission.
        /// Duplicate or <c>null</c> registrations are ignored.
        /// </summary>
        /// <param name="transport">The transport implementation to add.</param>
        public static void RegisterTransport(IBugReportTransport transport)
        {
            if (transport != null && !CustomTransports.Contains(transport))
                CustomTransports.Add(transport);
        }

        /// <summary>
        /// Unregisters a previously registered custom <see cref="IBugReportTransport"/>.
        /// </summary>
        /// <param name="transport">The transport implementation to remove.</param>
        public static void UnregisterTransport(IBugReportTransport transport)
        {
            CustomTransports.Remove(transport);
        }

        /// <summary>
        /// Appends a manual input breadcrumb to the active instance's <see cref="InputBreadcrumbRecorder"/>.
        /// Has no effect if the reporter has not been initialized.
        /// </summary>
        /// <param name="device">Device name (for example, <c>"Keyboard"</c>, <c>"Gamepad"</c>, or <c>"UI"</c>).</param>
        /// <param name="control">Control or button identifier.</param>
        /// <param name="action">Action label (for example, <c>"Pressed"</c> or <c>"Clicked"</c>).</param>
        /// <param name="value">Optional formatted control value or position string.</param>
        public static void RecordInput(string device, string control, string action, string value = "")
        {
            _instance?._inputRecorder?.Record(device, control, action, value);
        }

        /// <summary>
        /// Captures a clean end-of-frame screenshot and opens the in-game bug reporter overlay,
        /// initializing the singleton with default settings if needed.
        /// </summary>
        public static void Open()
        {
            Open(initialTitle: null, initialDescription: null, severity: null, category: null);
        }

        /// <summary>
        /// Captures a clean end-of-frame screenshot and opens the in-game bug reporter overlay with optional pre-filled fields.
        /// Closes the debug console overlay first if open so it does not obscure the captured screenshot.
        /// </summary>
        /// <param name="initialTitle">Optional initial title to pre-fill in the form.</param>
        /// <param name="initialDescription">Optional initial description or repro steps to pre-fill.</param>
        /// <param name="severity">Optional initial severity selection.</param>
        /// <param name="category">Optional initial category selection.</param>
        public static void Open(
            string initialTitle,
            string initialDescription = null,
            BugSeverity? severity = null,
            BugCategory? category = null)
        {
            if (_instance == null)
                Initialize();

            _instance.OpenInternal(initialTitle, initialDescription, severity, category);
        }

        /// <summary>
        /// Captures a clean end-of-frame screenshot, builds a full <see cref="BugReportData"/> snapshot,
        /// and immediately submits it through all configured transports without opening the overlay.
        /// </summary>
        /// <param name="title">Short bug title.</param>
        /// <param name="description">Optional description or reproduction notes.</param>
        /// <param name="severity">Severity level (default <see cref="BugSeverity.Medium"/>).</param>
        /// <param name="category">Category (default <see cref="BugCategory.Gameplay"/>).</param>
        /// <param name="onComplete">Optional completion callback with per-transport results.</param>
        public static void QuickSubmit(
            string title,
            string description = "",
            BugSeverity severity = BugSeverity.Medium,
            BugCategory category = BugCategory.Gameplay,
            Action<List<TransportResult>> onComplete = null)
        {
            if (_instance == null)
                Initialize();

            _instance.StartCoroutine(_instance.QuickSubmitCoroutine(title, description, severity, category, onComplete));
        }

        /// <summary>
        /// Closes the in-game bug reporter overlay and restores prior time scale and cursor state when configured.
        /// </summary>
        public static void Close()
        {
            _instance?.CloseInternal();
        }

        /// <summary>
        /// Opens the bug reporter overlay if closed, or closes it if currently visible.
        /// </summary>
        public static void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        /// <summary>
        /// Begins the end-of-frame screenshot capture coroutine and opens the overlay unless already visible or capturing.
        /// </summary>
        internal void OpenInternal(
            string initialTitle = null,
            string initialDescription = null,
            BugSeverity? severity = null,
            BugCategory? category = null)
        {
            if (_overlay == null || _overlay.IsVisible || _isCapturingScreenshot)
                return;

            // Hide the debug console first so the screenshot is unobstructed.
            DevConsoleController.Instance?.CloseConsole();

            StartCoroutine(CaptureScreenshotThenOpenCoroutine(initialTitle, initialDescription, severity, category));
        }

        /// <summary>
        /// Hides the overlay and restores cached <see cref="Time.timeScale"/> and <see cref="Cursor"/> state if modified on open.
        /// </summary>
        internal void CloseInternal()
        {
            if (_overlay == null || !_overlay.IsVisible)
                return;

            _overlay.Hide();

            if (_config.pauseGameWhileOpen)
                Time.timeScale = _previousTimeScale;

            if (_config.unlockCursorWhileOpen)
            {
                Cursor.lockState = _previousCursorLock;
                Cursor.visible = _previousCursorVisible;
            }
        }

        /// <summary>
        /// Waits until end of frame to capture the rendered screen before pausing, unlocking the cursor, and displaying the overlay.
        /// </summary>
        private IEnumerator CaptureScreenshotThenOpenCoroutine(
            string initialTitle,
            string initialDescription,
            BugSeverity? severity,
            BugCategory? category)
        {
            _isCapturingScreenshot = true;
            // Capture before showing IMGUI so the overlay never obscures the bug in the screenshot.
            yield return new WaitForEndOfFrame();

            byte[] pngBytes = null;
            Texture2D previewTex = null;
            try
            {
                previewTex = ScreenCapture.CaptureScreenshotAsTexture();
                if (previewTex != null)
                    pngBytes = previewTex.EncodeToPNG();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Haru.Diagnostics] Screenshot capture failed: {ex.Message}");
            }

            if (_config.pauseGameWhileOpen)
            {
                _previousTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }

            if (_config.unlockCursorWhileOpen)
            {
                _previousCursorLock = Cursor.lockState;
                _previousCursorVisible = Cursor.visible;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            _overlay.Show(
                previewTex,
                pngBytes,
                initialTitle,
                initialDescription,
                severity,
                category,
                _config == null || _config.attachConsoleHistoryByDefault);
            _isCapturingScreenshot = false;
        }

        /// <summary>
        /// Captures an unobstructed screenshot and submits a report directly without presenting the overlay.
        /// </summary>
        private IEnumerator QuickSubmitCoroutine(
            string title,
            string description,
            BugSeverity severity,
            BugCategory category,
            Action<List<TransportResult>> onComplete)
        {
            bool consoleWasOpen = DevConsoleController.Instance != null && DevConsoleController.Instance.IsConsoleOpen;
            if (consoleWasOpen)
                DevConsoleController.Instance.CloseConsole();

            yield return new WaitForEndOfFrame();

            byte[] pngBytes = null;
            Texture2D tempTex = null;
            try
            {
                tempTex = ScreenCapture.CaptureScreenshotAsTexture();
                if (tempTex != null)
                    pngBytes = tempTex.EncodeToPNG();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Haru.Diagnostics] Screenshot capture failed during quick submit: {ex.Message}");
            }
            finally
            {
                if (tempTex != null)
                    Destroy(tempTex);
            }

            if (consoleWasOpen)
                DevConsoleController.Instance?.OpenConsole();

            BugReportData report = BuildReport(
                title,
                description,
                severity,
                category,
                pngBytes,
                includeLogs: true,
                includeInputs: true,
                includeScene: true,
                includeConsole: _config == null || _config.attachConsoleHistoryByDefault);

            yield return SubmitReportCoroutine(report, onComplete);
        }

        /// <summary>
        /// Assembles a complete <see cref="BugReportData"/> snapshot from current device, performance, scene,
        /// log, input, debug console history/output, and registered <see cref="IBugContextProvider"/> sources,
        /// then invokes <see cref="OnReportCaptured"/>.
        /// </summary>
        /// <param name="title">Short bug summary; defaults to <c>"Untitled Bug Report"</c> when blank.</param>
        /// <param name="description">Detailed description or reproduction steps; coerced to empty string when <c>null</c>.</param>
        /// <param name="severity">Severity classification for the report.</param>
        /// <param name="category">Functional area classification for the report.</param>
        /// <param name="screenshotPng">Optional PNG-encoded screenshot bytes to attach, or <c>null</c>.</param>
        /// <param name="includeLogs">When <c>true</c>, includes the current log ring-buffer snapshot.</param>
        /// <param name="includeInputs">When <c>true</c>, includes the current input breadcrumb snapshot.</param>
        /// <param name="includeScene">When <c>true</c>, captures active and loaded scene hierarchy metadata.</param>
        /// <param name="includeConsole">When <c>true</c>, attaches the current debug console command history and output lines.</param>
        /// <returns>The populated <see cref="BugReportData"/> instance.</returns>
        public BugReportData BuildReport(
            string title,
            string description,
            BugSeverity severity,
            BugCategory category,
            byte[] screenshotPng,
            bool includeLogs = true,
            bool includeInputs = true,
            bool includeScene = true,
            bool includeConsole = true)
        {
            var report = new BugReportData
            {
                reportId = Guid.NewGuid().ToString("N").Substring(0, 8),
                createdAtUtc = DateTime.UtcNow.ToString("O"),
                title = string.IsNullOrWhiteSpace(title) ? "Untitled Bug Report" : title.Trim(),
                description = description ?? string.Empty,
                severity = severity,
                category = category,
                device = DeviceSnapshot.CaptureCurrent(),
                performance = _perfSampler?.CaptureSnapshot(),
                scene = includeScene ? SceneSnapshotCollector.Capture(_config != null ? _config.maxSceneRootObjects : 64) : null,
                logs = includeLogs && _logCapture != null ? _logCapture.GetSnapshot() : new List<LogEntry>(),
                inputs = includeInputs && _inputRecorder != null ? _inputRecorder.GetSnapshot() : new List<InputBreadcrumb>(),
                customContext = CollectCustomContext(),
                console = includeConsole ? DevConsoleController.CaptureConsoleSnapshot() : null,
                screenshotPng = screenshotPng
            };

            OnReportCaptured?.Invoke(report);
            return report;
        }

        /// <summary>
        /// Packages <paramref name="report"/> into a <c>.zip</c> bundle and dispatches it sequentially to all enabled and configured transports.
        /// </summary>
        /// <param name="report">The report snapshot to package and send.</param>
        /// <param name="onComplete">Optional callback invoked on the main thread with the per-transport <see cref="TransportResult"/> list.</param>
        public void SubmitReport(BugReportData report, Action<List<TransportResult>> onComplete = null)
        {
            StartCoroutine(SubmitReportCoroutine(report, onComplete));
        }

        /// <summary>
        /// Builds the archive once, runs each configured transport coroutine in order, and broadcasts results.
        /// </summary>
        private IEnumerator SubmitReportCoroutine(BugReportData report, Action<List<TransportResult>> onComplete)
        {
            byte[] zipBytes = BugReportBundle.CreateZipBytes(report);
            List<IBugReportTransport> transports = CollectActiveTransports();
            var results = new List<TransportResult>(transports.Count);

            foreach (IBugReportTransport transport in transports)
            {
                if (transport == null || !transport.IsConfigured)
                    continue;

                TransportResult result = null;
                yield return transport.SendAsync(report, zipBytes, r => result = r);
                if (result != null)
                    results.Add(result);
            }

            OnReportSubmitted?.Invoke(results);
            onComplete?.Invoke(results);
        }

        /// <summary>
        /// Instantiates built-in transports enabled in <see cref="_config"/> and appends all custom registered transports.
        /// </summary>
        private List<IBugReportTransport> CollectActiveTransports()
        {
            var list = new List<IBugReportTransport>();

            if (_config != null)
            {
                if (_config.enableLocalZipExport)
                    list.Add(new LocalZipTransport(_config.GetEffectiveOutputDirectory()));

                if (_config.enableWebhook)
                {
                    list.Add(new WebhookTransport(
                        _config.webhookUrl,
                        _config.webhookAttachZip,
                        BugReporterConfig.ReadEnvSecret(_config.webhookBearerTokenEnvVar)));
                }

                if (_config.enableGitHubIssues)
                {
                    list.Add(new GitHubIssuesTransport(
                        _config.githubOwner,
                        _config.githubRepo,
                        BugReporterConfig.ReadEnvSecret(_config.githubTokenEnvVar)));
                }

                if (_config.enableTrello)
                {
                    list.Add(new TrelloCardTransport(
                        BugReporterConfig.ReadEnvSecret(_config.trelloApiKeyEnvVar),
                        BugReporterConfig.ReadEnvSecret(_config.trelloTokenEnvVar),
                        _config.trelloListId));
                }
            }

            foreach (IBugReportTransport custom in CustomTransports)
                list.Add(custom);

            return list;
        }

        /// <summary>
        /// Invokes every registered <see cref="IBugContextProvider"/> in isolation, logging warnings if a provider throws.
        /// </summary>
        private static List<ContextSection> CollectCustomContext()
        {
            var sections = new List<ContextSection>();
            foreach (IBugContextProvider provider in ContextProviders)
            {
                if (provider == null)
                    continue;

                try
                {
                    var dict = new Dictionary<string, string>();
                    provider.PopulateContext(dict);
                    var section = new ContextSection
                    {
                        sectionName = string.IsNullOrWhiteSpace(provider.SectionName) ? provider.GetType().Name : provider.SectionName
                    };
                    foreach (KeyValuePair<string, string> kv in dict)
                        section.entries.Add(new KeyValueEntry(kv.Key, kv.Value));
                    sections.Add(section);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[Haru.Diagnostics] Context provider '{provider.GetType().Name}' threw: {ex.Message}");
                }
            }
            return sections;
        }

        /// <summary>
        /// Samples frame timing each frame and, when the New Input System bridge is inactive, polls the toggle hotkey and legacy input breadcrumbs.
        /// </summary>
        private void Update()
        {
            _perfSampler?.SampleFrame(Time.unscaledDeltaTime);

            if (!DevQAInputHooks.IsInputSystemBridgeActive)
            {
                if (_config != null && _config.toggleHotkey != KeyCode.None && DevQAInputHooks.WasKeyPressedThisFrame(_config.toggleHotkey))
                {
                    Toggle();
                }

#if ENABLE_LEGACY_INPUT_MANAGER
                bool consoleOpen = DevConsoleController.Instance != null && DevConsoleController.Instance.IsConsoleOpen;
                if (!IsOpen && !consoleOpen)
                {
                    _inputRecorder?.PollLegacyInput();
                }
#endif
            }
        }

        private void OnGUI()
        {
            _overlay?.OnGUI();
        }

        /// <summary>
        /// Disposes capture services and overlay textures and clears the static singleton reference.
        /// </summary>
        private void OnDestroy()
        {
            _logCapture?.Dispose();
            _perfSampler?.Dispose();
            _overlay?.Dispose();
            if (_instance == this)
                _instance = null;
        }
    }
}
