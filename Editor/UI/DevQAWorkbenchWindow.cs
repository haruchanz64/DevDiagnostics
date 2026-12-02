using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Haru.Diagnostics.BugReporting;
using Haru.Diagnostics.Commands;
using Haru.Diagnostics.Console;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Haru.Diagnostics.Editor.UI
{
    /// <summary>
    /// Unified Unity 6 UI Toolkit Editor Workbench combining:
    /// <list type="number">
    /// <item><b>Debug Console:</b> Live Play Mode / Edit Mode command runner with autocomplete, history, searchable command catalog, and live output.</item>
    /// <item><b>Bug Report Viewer:</b> Inspects exported <c>.zip</c> bug bundles with screenshot preview, KPIs, searchable/filterable logs, input breadcrumbs, scene hierarchy, and attached console history.</item>
    /// <item><b>Settings / Config:</b> Manages <see cref="BugReporterConfig"/> inline and displays release-build command stripping and Input System bridge status.</item>
    /// </list>
    /// </summary>
    public sealed class DevQAWorkbenchWindow : EditorWindow
    {
        private const int MaxLocalOutputLines = 200;

        private enum MainTab
        {
            DebugConsole = 0,
            BugReportViewer = 1,
            Settings = 2
        }

        private enum ViewerSubTab
        {
            Overview = 0,
            Logs = 1,
            Inputs = 2,
            Scene = 3,
            Console = 4
        }

        private MainTab _activeTab = MainTab.DebugConsole;
        private ViewerSubTab _viewerSubTab = ViewerSubTab.Overview;

        // Shared shell elements
        private Button[] _mainTabButtons;
        private VisualElement _bodyHost;
        private Label _connectionBadge;
        private Label _statusLabel;

        // Debug Console tab state
        private DebugCommandRegistry _editorRegistry;
        private readonly CommandHistory _history = new CommandHistory(50);
        private readonly List<string> _localOutputLines = new List<string>();
        private readonly List<string> _currentSuggestions = new List<string>();
        private int _suggestionIndex;
        private DevConsoleController _boundController;
        private string _commandSearchQuery = string.Empty;

        private Button _toggleInGameButton;
        private Button _addControllerButton;
        private TextField _commandInputField;
        private VisualElement _suggestionsRow;
        private TextField _commandSearchField;
        private Label _catalogCountLabel;
        private ScrollView _catalogScroll;
        private ScrollView _outputScroll;

        // Bug Report Viewer tab state
        private string _loadedZipPath = string.Empty;
        private BugReportData _loadedReport;
        private Texture2D _screenshotTex;
        private string _loadError;
        private string _logSearch = string.Empty;
        private bool _showInfoLogs = true;
        private bool _showWarnLogs = true;
        private bool _showErrorLogs = true;
        private VisualElement _viewerContentHost;
        private Button[] _viewerSubTabButtons;
        private DropdownField _localReportsDropdown;
        private List<string> _localReportPaths = new List<string>();

        // Settings tab state
        private BugReporterConfig _selectedConfig;

        /// <summary>
        /// Opens or focuses the Haru.Diagnostics Editor Workbench window.
        /// </summary>
        [MenuItem("Tools/Haru/Analysis/Diagnostics/DevQA Workbench", false, 160)]
        public static void ShowWindow()
        {
            ShowWindow(0);
        }

        /// <summary>
        /// Opens or focuses the Haru.Diagnostics Editor Workbench on a specific tab index (0 = Console, 1 = Bug Viewer, 2 = Settings).
        /// </summary>
        public static void ShowWindow(int initialTab)
        {
            var window = GetWindow<DevQAWorkbenchWindow>("DevQA Workbench");
            window.minSize = new Vector2(560f, 380f);
            window.Show();
            if (window._mainTabButtons != null)
            {
                window.SelectMainTab((MainTab)Mathf.Clamp(initialTab, 0, 2));
            }
            else
            {
                window._activeTab = (MainTab)Mathf.Clamp(initialTab, 0, 2);
            }
        }

        /// <summary>
        /// Ensures the effective local bug reports folder exists and reveals it in the OS file browser.
        /// </summary>
        [MenuItem("Tools/Haru/Analysis/Diagnostics/Open Local Bug Reports Folder", false, 161)]
        public static void OpenLocalReportsFolder()
        {
            string dir = ResolveEffectiveReportsDirectory(FindDefaultConfig());
            Directory.CreateDirectory(dir);
            EditorUtility.RevealInFinder(dir);
        }

        private void OnEnable()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            EditorApplication.hierarchyChanged += OnHierarchyChanged;
            _selectedConfig = FindDefaultConfig();
            RefreshEditorRegistry();
            RebindActiveController();
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.hierarchyChanged -= OnHierarchyChanged;
            UnbindActiveController();
            DisposeScreenshot();
        }

        /// <summary>
        /// Builds the UI Toolkit workbench header, primary navigation tabs, active tab body host, and status bar.
        /// </summary>
        public void CreateGUI()
        {
            rootVisualElement.Clear();
            rootVisualElement.AddToClassList("dqa-root");
            AttachStyles(rootVisualElement);

            BuildHeader(rootVisualElement);
            BuildMainTabs(rootVisualElement);

            _bodyHost = new VisualElement();
            _bodyHost.AddToClassList("dqa-body-host");
            rootVisualElement.Add(_bodyHost);

            _statusLabel = new Label("Haru.Diagnostics ready.");
            _statusLabel.AddToClassList("dqa-status");
            rootVisualElement.Add(_statusLabel);

            SelectMainTab(_activeTab);
        }

        private void BuildHeader(VisualElement root)
        {
            var header = new VisualElement();
            header.AddToClassList("dqa-header");

            var left = new VisualElement();
            left.AddToClassList("dqa-header-left");

            var title = new Label("Haru.Diagnostics — Debug Console & QA Workbench");
            title.AddToClassList("dqa-title");
            left.Add(title);

            _connectionBadge = new Label();
            _connectionBadge.AddToClassList("dqa-badge");
            left.Add(_connectionBadge);

            header.Add(left);

            var right = new VisualElement();
            right.AddToClassList("dqa-header-right");

            var bugBtn = new Button(QuickTriggerBugReport) { text = "Trigger Bug Report" };
            right.Add(bugBtn);

            header.Add(right);
            root.Add(header);
        }

        private void BuildMainTabs(VisualElement root)
        {
            var tabs = new VisualElement();
            tabs.AddToClassList("dqa-tabs");

            _mainTabButtons = new[]
            {
                CreateMainTabButton("Debug Console", MainTab.DebugConsole),
                CreateMainTabButton("Bug Report Viewer", MainTab.BugReportViewer),
                CreateMainTabButton("Settings & Build Status", MainTab.Settings)
            };

            for (int i = 0; i < _mainTabButtons.Length; i++)
                tabs.Add(_mainTabButtons[i]);

            root.Add(tabs);
        }

        private Button CreateMainTabButton(string label, MainTab tab)
        {
            var btn = new Button(() => SelectMainTab(tab)) { text = label };
            btn.AddToClassList("dqa-tab-btn");
            return btn;
        }

        private void SelectMainTab(MainTab tab)
        {
            _activeTab = tab;
            if (_mainTabButtons != null)
            {
                for (int i = 0; i < _mainTabButtons.Length; i++)
                    _mainTabButtons[i].EnableInClassList("dqa-tab-btn--active", i == (int)tab);
            }

            if (_bodyHost == null) return;
            _bodyHost.Clear();

            switch (tab)
            {
                case MainTab.DebugConsole:
                    BuildDebugConsoleTab(_bodyHost);
                    break;
                case MainTab.BugReportViewer:
                    BuildBugReportViewerTab(_bodyHost);
                    break;
                case MainTab.Settings:
                    BuildSettingsTab(_bodyHost);
                    break;
            }

            RefreshConnectionBadge();
        }

        // =====================================================================
        // TAB 1: DEBUG CONSOLE
        // =====================================================================

        private void BuildDebugConsoleTab(VisualElement host)
        {
            var actionsCard = new VisualElement();
            actionsCard.AddToClassList("dqa-card");
            actionsCard.style.flexShrink = 0f;

            var btnRow = new VisualElement();
            btnRow.AddToClassList("dqa-row");

            _addControllerButton = new Button(() =>
            {
                DevConsoleSceneUtility.EnsureDevConsoleControllerInScene();
                RebindActiveController();
                RefreshConsoleViews();
            }) { text = "Add DevConsoleController" };
            btnRow.Add(_addControllerButton);

            _toggleInGameButton = new Button(() =>
            {
                if (DevConsoleController.Instance != null)
                {
                    DevConsoleController.Instance.ToggleConsole();
                    RefreshConnectionBadge();
                }
            }) { text = "Toggle In-Game Console" };
            btnRow.Add(_toggleInGameButton);

            btnRow.Add(new Button(() =>
            {
                RefreshEditorRegistry();
                RebindActiveController();
                RefreshConsoleViews();
                SetStatus("Refreshed discovered debug commands.");
            }) { text = "Refresh Commands" });

            btnRow.Add(new Button(ClearActiveOutput) { text = "Clear Output" });
            actionsCard.Add(btnRow);

            // Command runner input bar
            var inputRow = new VisualElement();
            inputRow.style.flexDirection = FlexDirection.Row;
            inputRow.style.alignItems = Align.Center;

            _commandInputField = new TextField();
            _commandInputField.style.flexGrow = 1f;
            _commandInputField.style.marginRight = 4f;
            _commandInputField.RegisterValueChangedCallback(evt =>
            {
                _history.ResetNavigation();
                UpdateSuggestions(evt.newValue);
            });
            _commandInputField.RegisterCallback<KeyDownEvent>(OnCommandInputKeyDown, TrickleDown.TrickleDown);
            inputRow.Add(_commandInputField);

            var runButton = new Button(ExecuteCurrentInput) { text = "Run" };
            runButton.style.width = 64f;
            inputRow.Add(runButton);
            actionsCard.Add(inputRow);

            _suggestionsRow = new VisualElement();
            _suggestionsRow.style.flexDirection = FlexDirection.Row;
            _suggestionsRow.style.flexWrap = Wrap.Wrap;
            _suggestionsRow.style.marginTop = 4f;
            actionsCard.Add(_suggestionsRow);

            host.Add(actionsCard);

            // Split pane: Command Catalog (left) & Console Output (right)
            var split = new TwoPaneSplitView(0, 290f, TwoPaneSplitViewOrientation.Horizontal);
            split.style.flexGrow = 1f;
            split.style.minHeight = 160f;

            var leftPane = new VisualElement();
            leftPane.style.flexGrow = 1f;
            leftPane.style.paddingRight = 6f;
            leftPane.style.minHeight = 0f;

            var leftHeader = new VisualElement();
            leftHeader.style.flexDirection = FlexDirection.Row;
            leftHeader.style.alignItems = Align.Center;
            leftHeader.style.marginBottom = 4f;

            var catalogTitle = MakeSectionTitle("Registered Commands");
            catalogTitle.style.flexGrow = 1f;
            catalogTitle.style.marginBottom = 0f;
            leftHeader.Add(catalogTitle);

            _catalogCountLabel = new Label();
            _catalogCountLabel.AddToClassList("dqa-muted");
            leftHeader.Add(_catalogCountLabel);
            leftPane.Add(leftHeader);

            _commandSearchField = new TextField { value = _commandSearchQuery };
            _commandSearchField.tooltip = "Filter commands by ID, format, or description";
            _commandSearchField.style.marginBottom = 4f;
            _commandSearchField.RegisterValueChangedCallback(evt =>
            {
                _commandSearchQuery = evt.newValue ?? string.Empty;
                RefreshCatalog();
            });
            leftPane.Add(_commandSearchField);

            _catalogScroll = new ScrollView(ScrollViewMode.Vertical);
            _catalogScroll.style.flexGrow = 1f;
            leftPane.Add(_catalogScroll);
            split.Add(leftPane);

            var rightPane = new VisualElement();
            rightPane.style.flexGrow = 1f;
            rightPane.style.paddingLeft = 6f;
            rightPane.style.minHeight = 0f;

            rightPane.Add(MakeSectionTitle("Console Output"));

            _outputScroll = new ScrollView(ScrollViewMode.Vertical);
            _outputScroll.AddToClassList("dqa-console-output");
            rightPane.Add(_outputScroll);
            split.Add(rightPane);

            host.Add(split);

            RefreshConsoleViews();
        }

        private void OnCommandInputKeyDown(KeyDownEvent evt)
        {
            if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
            {
                ExecuteCurrentInput();
                evt.StopPropagation();
                rootVisualElement?.panel?.focusController?.IgnoreEvent(evt);
            }
            else if (evt.keyCode == KeyCode.Tab)
            {
                if (_currentSuggestions.Count > 0)
                {
                    if (_suggestionIndex < 0 || _suggestionIndex >= _currentSuggestions.Count)
                        _suggestionIndex = 0;

                    string chosen = _currentSuggestions[_suggestionIndex];
                    _suggestionIndex = (_suggestionIndex + 1) % _currentSuggestions.Count;
                    SetCommandInput(chosen);
                }

                evt.StopPropagation();
                rootVisualElement?.panel?.focusController?.IgnoreEvent(evt);
            }
            else if (evt.keyCode == KeyCode.UpArrow)
            {
                string prev = _history.NavigatePrevious();
                if (prev != null)
                    SetCommandInput(prev);

                evt.StopPropagation();
                rootVisualElement?.panel?.focusController?.IgnoreEvent(evt);
            }
            else if (evt.keyCode == KeyCode.DownArrow)
            {
                string next = _history.NavigateNext();
                if (next != null)
                    SetCommandInput(next);

                evt.StopPropagation();
                rootVisualElement?.panel?.focusController?.IgnoreEvent(evt);
            }
        }

        private void SetCommandInput(string value)
        {
            if (_commandInputField == null) return;
            _commandInputField.SetValueWithoutNotify(value ?? string.Empty);
            UpdateSuggestions(value);
            _commandInputField.Focus();
            _commandInputField.SelectRange(value?.Length ?? 0, value?.Length ?? 0);
        }

        private void ExecuteCurrentInput()
        {
            string input = _commandInputField?.value;
            if (string.IsNullOrWhiteSpace(input)) return;

            ExecuteLine(input);
            _commandInputField.SetValueWithoutNotify(string.Empty);
            UpdateSuggestions(string.Empty);
        }

        private void ExecuteLine(string inputLine)
        {
            if (string.IsNullOrWhiteSpace(inputLine)) return;

            _history.Push(inputLine);

            if (Application.isPlaying && DevConsoleController.Instance != null)
            {
                RebindActiveController();
                var playResult = DevConsoleController.Instance.ExecuteCommand(inputLine);
                SetStatus(playResult.Succeeded
                    ? $"Executed '{playResult.CommandId}'."
                    : playResult.Message);
                RefreshOutput();
                return;
            }

            DebugCommandRegistry registry = GetActiveRegistry();
            string trimmed = inputLine.Trim();

            if (string.Equals(trimmed, "clear", StringComparison.OrdinalIgnoreCase))
            {
                _localOutputLines.Clear();
                RefreshOutput();
                return;
            }

            AppendLocalOutput($"> {trimmed}");

            if (string.Equals(trimmed, "help", StringComparison.OrdinalIgnoreCase))
            {
                AppendLocalOutput("Available Commands:");
                foreach (var cmd in registry.Commands)
                {
                    if (cmd != null)
                        AppendLocalOutput($"- {cmd.commandFormat} : {cmd.commandDescription}");
                }
                RefreshOutput();
                return;
            }

            var result = registry.Execute(trimmed);
            if (result.Succeeded)
            {
                AppendLocalOutput($"[OK] Executed '{result.CommandId}'");
                SetStatus($"Executed '{result.CommandId}' (Edit Mode).");
            }
            else if (!string.IsNullOrEmpty(result.Message))
            {
                AppendLocalOutput($"[!] {result.Message}");
                SetStatus(result.Message);
            }

            RefreshOutput();
        }

        private void ClearActiveOutput()
        {
            if (Application.isPlaying && DevConsoleController.Instance != null)
                DevConsoleController.Instance.ClearOutput();
            else
                _localOutputLines.Clear();

            RefreshOutput();
            SetStatus("Cleared console output.");
        }

        private void AppendLocalOutput(string line)
        {
            _localOutputLines.Add(line);
            while (_localOutputLines.Count > MaxLocalOutputLines)
                _localOutputLines.RemoveAt(0);
        }

        private DebugCommandRegistry GetActiveRegistry()
        {
            if (Application.isPlaying && DevConsoleController.Instance != null && DevConsoleController.Instance.Registry != null)
                return DevConsoleController.Instance.Registry;

            if (_editorRegistry == null)
                RefreshEditorRegistry();

            return _editorRegistry;
        }

        private void RefreshEditorRegistry()
        {
            _editorRegistry = new DebugCommandRegistry();
            _editorRegistry.DiscoverFromAssemblies(
                AppDomain.CurrentDomain.GetAssemblies(),
                warning => Debug.LogWarning($"[DevQAWorkbench] {warning}"));
        }

        private void RefreshConsoleViews()
        {
            RefreshConnectionBadge();
            RefreshCatalog();
            RefreshOutput();
            UpdateSuggestions(_commandInputField?.value);
        }

        private void UpdateSuggestions(string input)
        {
            if (_suggestionsRow == null) return;

            _suggestionsRow.Clear();
            _currentSuggestions.Clear();
            _suggestionIndex = 0;

            if (string.IsNullOrWhiteSpace(input)) return;

            var suggestions = GetActiveRegistry().GetSuggestions(input);
            _currentSuggestions.AddRange(suggestions);

            int limit = Mathf.Min(8, suggestions.Count);
            for (int i = 0; i < limit; i++)
            {
                string suggestion = suggestions[i];
                var chip = new Button(() => SetCommandInput(suggestion)) { text = suggestion };
                chip.AddToClassList("dqa-chip");
                _suggestionsRow.Add(chip);
            }
        }

        private void RefreshCatalog()
        {
            if (_catalogScroll == null) return;

            _catalogScroll.Clear();
            var commands = GetActiveRegistry().Commands;
            int shown = 0;

            for (int i = 0; i < commands.Count; i++)
            {
                var cmd = commands[i];
                if (cmd == null || !MatchesCommandFilter(cmd, _commandSearchQuery))
                    continue;

                shown++;
                _catalogScroll.Add(BuildCommandCard(cmd));
            }

            if (_catalogCountLabel != null)
                _catalogCountLabel.text = $"{shown} / {commands.Count}";

            if (shown == 0)
            {
                var empty = new Label("No matching commands found.");
                empty.AddToClassList("dqa-muted");
                _catalogScroll.Add(empty);
            }
        }

        private VisualElement BuildCommandCard(DebugCommandBase cmd)
        {
            var card = new VisualElement();
            card.AddToClassList("dqa-command-card");

            var topRow = new VisualElement();
            topRow.style.flexDirection = FlexDirection.Row;
            topRow.style.alignItems = Align.Center;

            var idLabel = new Label(cmd.commandId);
            idLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            idLabel.style.flexGrow = 1f;
            topRow.Add(idLabel);

            var useBtn = new Button(() => SetCommandInput(cmd.commandId)) { text = "Use" };
            useBtn.style.height = 18f;
            useBtn.style.fontSize = 10f;
            topRow.Add(useBtn);

            if (string.Equals(cmd.commandFormat.Trim(), cmd.commandId.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                var runBtn = new Button(() => ExecuteLine(cmd.commandId)) { text = "Run" };
                runBtn.style.height = 18f;
                runBtn.style.fontSize = 10f;
                topRow.Add(runBtn);
            }

            card.Add(topRow);

            var formatLabel = new Label(cmd.commandFormat);
            formatLabel.AddToClassList("dqa-command-format");
            card.Add(formatLabel);

            if (!string.IsNullOrWhiteSpace(cmd.commandDescription))
            {
                var descLabel = new Label(cmd.commandDescription);
                descLabel.AddToClassList("dqa-muted");
                descLabel.style.marginTop = 2f;
                card.Add(descLabel);
            }

            return card;
        }

        private void RefreshOutput()
        {
            if (_outputScroll == null) return;

            _outputScroll.Clear();

            IReadOnlyList<string> lines = Application.isPlaying && DevConsoleController.Instance != null
                ? DevConsoleController.Instance.OutputLines
                : _localOutputLines;

            if (lines == null || lines.Count == 0)
            {
                var placeholder = new Label("Type a command above (e.g. 'help' or 'bugreport') and press Enter.");
                placeholder.AddToClassList("dqa-muted");
                _outputScroll.Add(placeholder);
                return;
            }

            for (int i = 0; i < lines.Count; i++)
            {
                string text = lines[i] ?? string.Empty;
                var lineLabel = new Label(text);
                lineLabel.AddToClassList("dqa-mono");
                lineLabel.style.marginBottom = 2f;

                if (text.StartsWith("> ", StringComparison.Ordinal))
                {
                    lineLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
                    lineLabel.style.color = new Color(0.55f, 0.84f, 1f, 1f);
                }
                else if (text.StartsWith("[!]", StringComparison.Ordinal))
                {
                    lineLabel.style.color = new Color(1f, 0.56f, 0.44f, 1f);
                }
                else if (text.StartsWith("[OK]", StringComparison.Ordinal))
                {
                    lineLabel.style.color = new Color(0.52f, 0.88f, 0.58f, 1f);
                }

                _outputScroll.Add(lineLabel);
            }

            _outputScroll.schedule.Execute(() =>
            {
                _outputScroll.scrollOffset = new Vector2(0f, float.MaxValue);
            });
        }

        private static bool MatchesCommandFilter(DebugCommandBase cmd, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;

            string trimmed = query.Trim();
            return cmd.commandId.IndexOf(trimmed, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   cmd.commandFormat.IndexOf(trimmed, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   cmd.commandDescription.IndexOf(trimmed, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // =====================================================================
        // TAB 2: BUG REPORT VIEWER
        // =====================================================================

        private void BuildBugReportViewerTab(VisualElement host)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("dqa-scroll-body");
            host.Add(scroll);

            var toolbarCard = new VisualElement();
            toolbarCard.AddToClassList("dqa-card");
            toolbarCard.Add(MakeSectionTitle("Bug Report Bundle Inspector"));

            var btnRow = new VisualElement();
            btnRow.AddToClassList("dqa-row");

            btnRow.Add(new Button(() =>
            {
                string defaultDir = ResolveEffectiveReportsDirectory(_selectedConfig);
                string path = EditorUtility.OpenFilePanel("Open Bug Report Bundle", Directory.Exists(defaultDir) ? defaultDir : "", "zip");
                if (!string.IsNullOrEmpty(path))
                {
                    LoadBundle(path);
                    RebuildBugViewerTabContent();
                }
            }) { text = "Open .zip..." });

            btnRow.Add(new Button(() =>
            {
                LoadLatestLocalBundle();
                RebuildBugViewerTabContent();
            }) { text = "Load Latest" });

            var copyMdBtn = new Button(() =>
            {
                if (_loadedReport == null) return;
                EditorGUIUtility.systemCopyBuffer = BugReportBundle.BuildMarkdownSummary(_loadedReport);
                SetStatus("Copied Markdown bug summary to clipboard.");
            }) { text = "Copy Markdown" };
            copyMdBtn.SetEnabled(_loadedReport != null);
            btnRow.Add(copyMdBtn);

            btnRow.Add(new Button(OpenLocalReportsFolder) { text = "Open Reports Folder" });
            toolbarCard.Add(btnRow);

            // Quick-pick dropdown for local bundles
            RefreshLocalReportPaths();
            var choices = _localReportPaths.Count > 0
                ? _localReportPaths.Select(Path.GetFileName).ToList()
                : new List<string> { "(No local .zip bundles found)" };
            int currentIdx = !string.IsNullOrEmpty(_loadedZipPath)
                ? _localReportPaths.FindIndex(p => string.Equals(p, _loadedZipPath, StringComparison.OrdinalIgnoreCase))
                : 0;
            if (currentIdx < 0) currentIdx = 0;

            _localReportsDropdown = new DropdownField("Quick Pick Local Bundle", choices, currentIdx);
            _localReportsDropdown.SetEnabled(_localReportPaths.Count > 0);
            _localReportsDropdown.RegisterValueChangedCallback(evt =>
            {
                int idx = _localReportsDropdown.index;
                if (idx >= 0 && idx < _localReportPaths.Count)
                {
                    LoadBundle(_localReportPaths[idx]);
                    RebuildBugViewerTabContent();
                }
            });
            toolbarCard.Add(_localReportsDropdown);

            if (!string.IsNullOrEmpty(_loadedZipPath))
            {
                var pathLbl = new Label($"Loaded: {_loadedZipPath}");
                pathLbl.AddToClassList("dqa-muted");
                toolbarCard.Add(pathLbl);
            }

            scroll.Add(toolbarCard);

            if (!string.IsNullOrEmpty(_loadError))
            {
                var errBox = new HelpBox(_loadError, HelpBoxMessageType.Error);
                scroll.Add(errBox);
            }

            if (_loadedReport == null)
            {
                scroll.Add(new HelpBox(
                    "Open a .zip bug report bundle (or click 'Load Latest' / pick from the dropdown above) to inspect screenshots, logs, input breadcrumbs, scene snapshots, and attached console history.",
                    HelpBoxMessageType.Info));
                return;
            }

            // Sub-tabs
            var subTabs = new VisualElement();
            subTabs.AddToClassList("dqa-subtabs");

            int consoleCount = (_loadedReport.console?.commandHistory?.Count ?? 0) + (_loadedReport.console?.outputLines?.Count ?? 0);
            _viewerSubTabButtons = new[]
            {
                CreateViewerSubTabButton("Overview", ViewerSubTab.Overview),
                CreateViewerSubTabButton($"Logs ({_loadedReport.logs?.Count ?? 0})", ViewerSubTab.Logs),
                CreateViewerSubTabButton($"Inputs ({_loadedReport.inputs?.Count ?? 0})", ViewerSubTab.Inputs),
                CreateViewerSubTabButton($"Scene ({_loadedReport.scene?.rootObjects?.Count ?? 0})", ViewerSubTab.Scene),
                CreateViewerSubTabButton($"Console ({consoleCount})", ViewerSubTab.Console)
            };

            for (int i = 0; i < _viewerSubTabButtons.Length; i++)
                subTabs.Add(_viewerSubTabButtons[i]);

            scroll.Add(subTabs);

            _viewerContentHost = new VisualElement();
            scroll.Add(_viewerContentHost);

            SelectViewerSubTab(_viewerSubTab);
        }

        private Button CreateViewerSubTabButton(string label, ViewerSubTab subTab)
        {
            var btn = new Button(() => SelectViewerSubTab(subTab)) { text = label };
            btn.AddToClassList("dqa-subtab-btn");
            return btn;
        }

        private void SelectViewerSubTab(ViewerSubTab subTab)
        {
            _viewerSubTab = subTab;
            if (_viewerSubTabButtons != null)
            {
                for (int i = 0; i < _viewerSubTabButtons.Length; i++)
                    _viewerSubTabButtons[i].EnableInClassList("dqa-subtab-btn--active", i == (int)subTab);
            }

            if (_viewerContentHost == null || _loadedReport == null) return;
            _viewerContentHost.Clear();

            switch (subTab)
            {
                case ViewerSubTab.Overview:
                    RenderViewerOverview(_viewerContentHost);
                    break;
                case ViewerSubTab.Logs:
                    RenderViewerLogs(_viewerContentHost);
                    break;
                case ViewerSubTab.Inputs:
                    RenderViewerInputs(_viewerContentHost);
                    break;
                case ViewerSubTab.Scene:
                    RenderViewerScene(_viewerContentHost);
                    break;
                case ViewerSubTab.Console:
                    RenderViewerConsole(_viewerContentHost);
                    break;
            }
        }

        private void RenderViewerOverview(VisualElement container)
        {
            var summaryCard = new VisualElement();
            summaryCard.AddToClassList("dqa-card");

            var titleRow = new VisualElement();
            titleRow.AddToClassList("dqa-row");

            var sevBadge = new Label(_loadedReport.severity.ToString().ToUpperInvariant());
            sevBadge.AddToClassList("dqa-badge");
            sevBadge.AddToClassList(_loadedReport.severity >= BugSeverity.High ? "dqa-badge--danger" : "dqa-badge--warn");
            titleRow.Add(sevBadge);

            var catBadge = new Label(_loadedReport.category.ToString());
            catBadge.AddToClassList("dqa-badge");
            catBadge.AddToClassList("dqa-badge--info");
            titleRow.Add(catBadge);

            var titleLbl = new Label(_loadedReport.title);
            titleLbl.AddToClassList("dqa-title");
            titleRow.Add(titleLbl);
            summaryCard.Add(titleRow);

            var meta = new Label($"Report ID: {_loadedReport.reportId}   |   Created (UTC): {_loadedReport.createdAtUtc}");
            meta.AddToClassList("dqa-muted");
            summaryCard.Add(meta);

            if (!string.IsNullOrWhiteSpace(_loadedReport.description))
            {
                var desc = new Label(_loadedReport.description);
                desc.AddToClassList("dqa-mono");
                desc.style.marginTop = 6f;
                summaryCard.Add(desc);
            }

            container.Add(summaryCard);

            if (_screenshotTex != null)
            {
                var shotCard = new VisualElement();
                shotCard.AddToClassList("dqa-card");
                shotCard.Add(MakeSectionTitle($"Screenshot Preview ({_screenshotTex.width} x {_screenshotTex.height})"));
                var img = new Image
                {
                    image = _screenshotTex,
                    scaleMode = ScaleMode.ScaleToFit
                };
                img.AddToClassList("dqa-screenshot-preview");
                shotCard.Add(img);
                container.Add(shotCard);
            }

            if (_loadedReport.performance != null)
            {
                var kpiRow = new VisualElement();
                kpiRow.AddToClassList("dqa-kpi-row");
                AddKpi(kpiRow, "Current FPS", _loadedReport.performance.currentFps.ToString("F1"));
                AddKpi(kpiRow, "Avg / Min FPS", $"{_loadedReport.performance.averageFps:F1} / {_loadedReport.performance.minFps:F1}");
                AddKpi(kpiRow, "Frame Time", $"{_loadedReport.performance.frameTimeMs:F2} ms");
                AddKpi(kpiRow, "Total Memory", $"{_loadedReport.performance.totalAllocatedMemoryMb:F1} MB");
                AddKpi(kpiRow, "Mono Used", $"{_loadedReport.performance.monoUsedMemoryMb:F1} MB");
                AddKpi(kpiRow, "GC Last Frame", $"{_loadedReport.performance.gcAllocatedBytesLastFrame} B");
                container.Add(kpiRow);
            }

            if (_loadedReport.device != null)
            {
                var devCard = new VisualElement();
                devCard.AddToClassList("dqa-card");
                devCard.Add(MakeSectionTitle("Device & Build"));
                devCard.Add(MakeMonoLine($"App: {_loadedReport.device.productName} v{_loadedReport.device.applicationVersion} (Unity {_loadedReport.device.unityVersion})"));
                devCard.Add(MakeMonoLine($"OS: {_loadedReport.device.operatingSystem} | Platform: {_loadedReport.device.platform}"));
                devCard.Add(MakeMonoLine($"Device: {_loadedReport.device.deviceModel} | CPU: {_loadedReport.device.processorType} ({_loadedReport.device.systemMemoryMb} MB RAM)"));
                devCard.Add(MakeMonoLine($"GPU: {_loadedReport.device.graphicsDeviceName} ({_loadedReport.device.graphicsMemoryMb} MB VRAM) | Res: {_loadedReport.device.screenResolution} | Quality: {_loadedReport.device.qualityLevel}"));
                container.Add(devCard);
            }

            if (_loadedReport.customContext != null && _loadedReport.customContext.Count > 0)
            {
                var ctxCard = new VisualElement();
                ctxCard.AddToClassList("dqa-card");
                ctxCard.Add(MakeSectionTitle("Custom Game Context"));

                foreach (ContextSection section in _loadedReport.customContext)
                {
                    var secLbl = new Label(section.sectionName);
                    secLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                    secLbl.style.marginTop = 4f;
                    ctxCard.Add(secLbl);

                    foreach (KeyValueEntry kv in section.entries)
                        ctxCard.Add(MakeMonoLine($"  {kv.key}: {kv.value}"));
                }

                container.Add(ctxCard);
            }
        }

        private void RenderViewerLogs(VisualElement container)
        {
            var filterCard = new VisualElement();
            filterCard.AddToClassList("dqa-card");

            var filterRow = new VisualElement();
            filterRow.AddToClassList("dqa-row");

            var searchField = new TextField("Search") { value = _logSearch };
            searchField.style.flexGrow = 1f;
            searchField.style.minWidth = 180f;
            searchField.RegisterValueChangedCallback(evt =>
            {
                _logSearch = evt.newValue ?? string.Empty;
                SelectViewerSubTab(ViewerSubTab.Logs);
            });
            filterRow.Add(searchField);

            var infoToggle = new Toggle("Info") { value = _showInfoLogs };
            infoToggle.RegisterValueChangedCallback(evt =>
            {
                _showInfoLogs = evt.newValue;
                SelectViewerSubTab(ViewerSubTab.Logs);
            });
            var warnToggle = new Toggle("Warn") { value = _showWarnLogs };
            warnToggle.RegisterValueChangedCallback(evt =>
            {
                _showWarnLogs = evt.newValue;
                SelectViewerSubTab(ViewerSubTab.Logs);
            });
            var errToggle = new Toggle("Error") { value = _showErrorLogs };
            errToggle.RegisterValueChangedCallback(evt =>
            {
                _showErrorLogs = evt.newValue;
                SelectViewerSubTab(ViewerSubTab.Logs);
            });

            filterRow.Add(infoToggle);
            filterRow.Add(warnToggle);
            filterRow.Add(errToggle);
            filterCard.Add(filterRow);
            container.Add(filterCard);

            if (_loadedReport.logs == null || _loadedReport.logs.Count == 0)
            {
                container.Add(new HelpBox("No logs captured in this bundle.", HelpBoxMessageType.Info));
                return;
            }

            int shown = 0;
            foreach (LogEntry entry in _loadedReport.logs)
            {
                bool isErr = entry.logType == "Error" || entry.logType == "Exception" || entry.logType == "Assert";
                bool isWarn = entry.logType == "Warning";
                if (isErr && !_showErrorLogs) continue;
                if (isWarn && !_showWarnLogs) continue;
                if (!isErr && !isWarn && !_showInfoLogs) continue;

                if (!string.IsNullOrEmpty(_logSearch) &&
                    entry.message.IndexOf(_logSearch, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                shown++;
                var box = new VisualElement();
                box.AddToClassList("dqa-log-item");
                if (isErr) box.AddToClassList("dqa-log-item--error");
                else if (isWarn) box.AddToClassList("dqa-log-item--warn");

                box.Add(MakeMonoLine($"[{entry.elapsedSeconds:F2}s] [{entry.logType}] {entry.message}"));
                if (!string.IsNullOrWhiteSpace(entry.stackTrace))
                {
                    var st = new Label(entry.stackTrace.TrimEnd());
                    st.AddToClassList("dqa-muted");
                    st.style.marginTop = 2f;
                    box.Add(st);
                }
                container.Add(box);
            }

            if (shown == 0)
            {
                var none = new Label("No log entries match the active search/severity filters.");
                none.AddToClassList("dqa-muted");
                container.Add(none);
            }
        }

        private void RenderViewerInputs(VisualElement container)
        {
            if (_loadedReport.inputs == null || _loadedReport.inputs.Count == 0)
            {
                container.Add(new HelpBox("No input breadcrumbs captured in this bundle.", HelpBoxMessageType.Info));
                return;
            }

            var card = new VisualElement();
            card.AddToClassList("dqa-card");
            card.Add(MakeSectionTitle($"Input Breadcrumb Timeline ({_loadedReport.inputs.Count})"));

            foreach (InputBreadcrumb b in _loadedReport.inputs)
            {
                var row = new VisualElement();
                row.AddToClassList("dqa-input-row");
                row.Add(MakeFixedCell($"{b.elapsedSeconds:F2}s", 64f));
                row.Add(MakeFixedCell(b.device, 120f));
                row.Add(MakeFixedCell(b.control, 140f));
                row.Add(MakeFixedCell(b.action, 85f));
                var valLbl = MakeMonoLine(b.value);
                valLbl.style.flexGrow = 1f;
                row.Add(valLbl);
                card.Add(row);
            }

            container.Add(card);
        }

        private void RenderViewerScene(VisualElement container)
        {
            if (_loadedReport.scene == null)
            {
                container.Add(new HelpBox("No scene snapshot captured in this bundle.", HelpBoxMessageType.Info));
                return;
            }

            var infoCard = new VisualElement();
            infoCard.AddToClassList("dqa-card");
            infoCard.Add(MakeSectionTitle($"Active Scene: {_loadedReport.scene.activeSceneName}"));
            infoCard.Add(MakeMonoLine($"Loaded Scenes: {string.Join(", ", _loadedReport.scene.loadedScenes)}"));
            infoCard.Add(MakeMonoLine($"Main Camera: Pos {_loadedReport.scene.mainCameraPosition ?? "(none)"} | Rot {_loadedReport.scene.mainCameraRotationEuler ?? "(none)"}"));
            container.Add(infoCard);

            if (_loadedReport.scene.rootObjects != null)
            {
                foreach (SceneObjectSummary obj in _loadedReport.scene.rootObjects)
                {
                    var item = new VisualElement();
                    item.AddToClassList("dqa-log-item");
                    string activeTag = obj.activeInHierarchy ? "Active" : "Inactive";
                    var header = new Label($"{obj.name}  ({activeTag}, {obj.childCount} children)  @ {obj.position}");
                    header.style.unityFontStyleAndWeight = FontStyle.Bold;
                    item.Add(header);
                    var comps = new Label(obj.components);
                    comps.AddToClassList("dqa-muted");
                    item.Add(comps);
                    container.Add(item);
                }
            }
        }

        private void RenderViewerConsole(VisualElement container)
        {
            if (_loadedReport.console == null || !_loadedReport.console.HasEntries)
            {
                container.Add(new HelpBox("No debug console command history or output was attached to this bundle.", HelpBoxMessageType.Info));
                return;
            }

            var historyCard = new VisualElement();
            historyCard.AddToClassList("dqa-card");
            int histCount = _loadedReport.console.commandHistory?.Count ?? 0;
            historyCard.Add(MakeSectionTitle($"Executed Command History ({histCount})"));

            if (histCount == 0)
            {
                var empty = new Label("No commands executed prior to this report.");
                empty.AddToClassList("dqa-muted");
                historyCard.Add(empty);
            }
            else
            {
                for (int i = 0; i < _loadedReport.console.commandHistory.Count; i++)
                    historyCard.Add(MakeMonoLine($"{i + 1}. {_loadedReport.console.commandHistory[i]}"));
            }
            container.Add(historyCard);

            var outCard = new VisualElement();
            outCard.AddToClassList("dqa-card");
            int outCount = _loadedReport.console.outputLines?.Count ?? 0;
            outCard.Add(MakeSectionTitle($"Console Output Buffer ({outCount})"));

            if (outCount == 0)
            {
                var empty = new Label("Console output buffer was empty.");
                empty.AddToClassList("dqa-muted");
                outCard.Add(empty);
            }
            else
            {
                for (int i = 0; i < _loadedReport.console.outputLines.Count; i++)
                    outCard.Add(MakeMonoLine(_loadedReport.console.outputLines[i]));
            }
            container.Add(outCard);
        }

        private void RebuildBugViewerTabContent()
        {
            if (_activeTab == MainTab.BugReportViewer)
                SelectMainTab(MainTab.BugReportViewer);
        }

        private void RefreshLocalReportPaths()
        {
            _localReportPaths.Clear();
            string dir = ResolveEffectiveReportsDirectory(_selectedConfig);
            if (!Directory.Exists(dir)) return;

            string[] files = Directory.GetFiles(dir, "*.zip");
            Array.Sort(files, (a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
            _localReportPaths.AddRange(files);
        }

        private void LoadLatestLocalBundle()
        {
            RefreshLocalReportPaths();
            if (_localReportPaths.Count == 0)
            {
                string dir = ResolveEffectiveReportsDirectory(_selectedConfig);
                _loadError = $"No .zip bug report bundles found in: {dir}";
                SetStatus(_loadError);
                return;
            }

            LoadBundle(_localReportPaths[0]);
        }

        private void LoadBundle(string zipPath)
        {
            _loadError = null;
            DisposeScreenshot();

            try
            {
                _loadedReport = BugReportBundle.LoadFromZipFile(zipPath);
                _loadedZipPath = zipPath;

                if (_loadedReport.screenshotPng != null && _loadedReport.screenshotPng.Length > 0)
                {
                    _screenshotTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    _screenshotTex.LoadImage(_loadedReport.screenshotPng);
                }

                SetStatus($"Loaded bug report bundle '{Path.GetFileName(zipPath)}'.");
            }
            catch (Exception ex)
            {
                _loadedReport = null;
                _loadError = $"Failed to load bug report bundle: {ex.Message}";
                SetStatus(_loadError);
            }
        }

        private void DisposeScreenshot()
        {
            if (_screenshotTex != null)
            {
                DestroyImmediate(_screenshotTex);
                _screenshotTex = null;
            }
        }

        // =====================================================================
        // TAB 3: SETTINGS & BUILD STATUS
        // =====================================================================

        private void BuildSettingsTab(VisualElement host)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("dqa-scroll-body");
            host.Add(scroll);

            // Build-Stripping & Input Bridge Status Card
            var statusCard = new VisualElement();
            statusCard.AddToClassList("dqa-card");
            statusCard.Add(MakeSectionTitle("Build Stripping & Runtime Capabilities"));

            bool devBuildEnabled = EditorUserBuildSettings.development;
            bool releaseOverrideDefined = HasDefineInActiveBuildTarget("DEVQA_ALLOW_COMMANDS_IN_RELEASE");
            bool playerCommandsActive = devBuildEnabled || releaseOverrideDefined;

            var badgeRow = new VisualElement();
            badgeRow.AddToClassList("dqa-row");

            var bugBadge = new Label("Bug Reporter: ACTIVE IN ALL BUILDS");
            bugBadge.AddToClassList("dqa-badge");
            bugBadge.AddToClassList("dqa-badge--ok");
            badgeRow.Add(bugBadge);

            var cmdBadge = new Label(playerCommandsActive
                ? "Player Build Commands: ACTIVE"
                : "Player Build Commands: STRIPPED (Release Safe)");
            cmdBadge.AddToClassList("dqa-badge");
            cmdBadge.AddToClassList(playerCommandsActive ? "dqa-badge--warn" : "dqa-badge--ok");
            badgeRow.Add(cmdBadge);

#if DEVQA_INPUT_SYSTEM
            var inputBadge = new Label("Input Backend: New Input System Bridge");
            inputBadge.AddToClassList("dqa-badge");
            inputBadge.AddToClassList("dqa-badge--info");
#else
            var inputBadge = new Label("Input Backend: Zero-Dependency / Legacy Fallback");
            inputBadge.AddToClassList("dqa-badge");
            inputBadge.AddToClassList("dqa-badge--info");
#endif
            badgeRow.Add(inputBadge);
            statusCard.Add(badgeRow);

            var detailText = playerCommandsActive
                ? $"Debug Commands are active in Editor Play Mode and will remain ENABLED in player builds for {EditorUserBuildSettings.activeBuildTarget} " +
                  (releaseOverrideDefined ? "(DEVQA_ALLOW_COMMANDS_IN_RELEASE define is set)." : "(Development Build is enabled in Build Settings).")
                : $"Debug Commands are active in Editor Play Mode and will be STRIPPED (safe compile-only no-ops) in Release builds for {EditorUserBuildSettings.activeBuildTarget}. " +
                  "Enable 'Development Build' or define DEVQA_ALLOW_COMMANDS_IN_RELEASE to include them in builds.";
            var detailLbl = new Label(detailText);
            detailLbl.AddToClassList("dqa-muted");
            statusCard.Add(detailLbl);
            scroll.Add(statusCard);

            // Config Asset Management Card
            var cfgCard = new VisualElement();
            cfgCard.AddToClassList("dqa-card");
            cfgCard.Add(MakeSectionTitle("Active BugReporterConfig Asset"));

            var cfgField = new ObjectField("Config Asset")
            {
                objectType = typeof(BugReporterConfig),
                value = _selectedConfig
            };
            cfgField.RegisterValueChangedCallback(evt =>
            {
                _selectedConfig = evt.newValue as BugReporterConfig;
                SelectMainTab(MainTab.Settings);
            });
            cfgCard.Add(cfgField);

            var cfgBtnRow = new VisualElement();
            cfgBtnRow.AddToClassList("dqa-row");

            cfgBtnRow.Add(new Button(CreateDefaultResourcesConfig) { text = "Create Resources/BugReporterConfig" });

            var selectBtn = new Button(() =>
            {
                if (_selectedConfig != null)
                {
                    Selection.activeObject = _selectedConfig;
                    EditorGUIUtility.PingObject(_selectedConfig);
                }
            }) { text = "Ping Asset" };
            selectBtn.SetEnabled(_selectedConfig != null);
            cfgBtnRow.Add(selectBtn);

            cfgBtnRow.Add(new Button(OpenLocalReportsFolder) { text = "Open Local Reports Folder" });
            cfgCard.Add(cfgBtnRow);
            scroll.Add(cfgCard);

            if (_selectedConfig != null)
            {
                var inspectorCard = new VisualElement();
                inspectorCard.AddToClassList("dqa-card");
                inspectorCard.Add(MakeSectionTitle($"Inspector: {_selectedConfig.name}"));
                inspectorCard.Add(new InspectorElement(_selectedConfig));
                scroll.Add(inspectorCard);
            }
            else
            {
                scroll.Add(new HelpBox(
                    "No BugReporterConfig asset found. Haru.Diagnostics works zero-config with defaults (F9 = Bug Reporter, BackQuote = Console), or click 'Create Resources/BugReporterConfig' to customize hotkeys, buffer sizes, and remote transports.",
                    HelpBoxMessageType.Info));
            }
        }

        private void CreateDefaultResourcesConfig()
        {
            const string folder = "Assets/Resources";
            const string assetPath = "Assets/Resources/BugReporterConfig.asset";

            if (!AssetDatabase.IsValidFolder(folder))
            {
                AssetDatabase.CreateFolder("Assets", "Resources");
            }

            var existing = AssetDatabase.LoadAssetAtPath<BugReporterConfig>(assetPath);
            if (existing != null)
            {
                _selectedConfig = existing;
                Selection.activeObject = existing;
                EditorGUIUtility.PingObject(existing);
                SetStatus($"Selected existing config at {assetPath}.");
                SelectMainTab(MainTab.Settings);
                return;
            }

            var asset = CreateInstance<BugReporterConfig>();
            AssetDatabase.CreateAsset(asset, assetPath);
            AssetDatabase.SaveAssets();
            _selectedConfig = asset;
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
            SetStatus($"Created BugReporterConfig at {assetPath}.");
            SelectMainTab(MainTab.Settings);
        }

        private static bool HasDefineInActiveBuildTarget(string symbol)
        {
            NamedBuildTarget target = NamedBuildTarget.FromBuildTargetGroup(EditorUserBuildSettings.selectedBuildTargetGroup);
            string defines = PlayerSettings.GetScriptingDefineSymbols(target);
            if (string.IsNullOrEmpty(defines))
                return false;

            string[] parts = defines.Split(';');
            for (int i = 0; i < parts.Length; i++)
            {
                if (string.Equals(parts[i].Trim(), symbol, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        // =====================================================================
        // SHARED HELPERS & LIFECYCLE
        // =====================================================================

        private void QuickTriggerBugReport()
        {
            if (Application.isPlaying)
            {
                BugReporter.Open();
                SetStatus("Opened in-game Bug Reporter overlay.");
            }
            else
            {
                var report = new BugReportData
                {
                    reportId = Guid.NewGuid().ToString("N").Substring(0, 8),
                    createdAtUtc = DateTime.UtcNow.ToString("O"),
                    title = "Editor Snapshot Report",
                    description = "Captured from DevQA Workbench in Edit Mode.",
                    severity = BugSeverity.Medium,
                    category = BugCategory.Other,
                    device = DeviceSnapshot.CaptureCurrent(),
                    scene = SceneSnapshotCollector.Capture(),
                    console = _localOutputLines.Count > 0 || _history.Count > 0
                        ? new ConsoleSnapshot
                        {
                            commandHistory = new List<string>(_history.Entries),
                            outputLines = new List<string>(_localOutputLines)
                        }
                        : null
                };

                string dir = ResolveEffectiveReportsDirectory(_selectedConfig);
                string saved = BugReportBundle.SaveZipToFile(report, dir);
                LoadBundle(saved);
                SelectMainTab(MainTab.BugReportViewer);
                SetStatus($"Captured Edit Mode bug bundle: {Path.GetFileName(saved)}");
            }
        }

        private void RefreshConnectionBadge()
        {
            if (_connectionBadge == null) return;

            bool hasSceneController = FindAnyObjectByType<DevConsoleController>(FindObjectsInactive.Include) != null;

            _connectionBadge.RemoveFromClassList("dqa-badge--ok");
            _connectionBadge.RemoveFromClassList("dqa-badge--warn");
            _connectionBadge.RemoveFromClassList("dqa-badge--info");

            if (Application.isPlaying && DevConsoleController.Instance != null)
            {
                _connectionBadge.text = DevConsoleController.Instance.IsConsoleOpen
                    ? "Play Mode · Console Open"
                    : "Play Mode · Connected";
                _connectionBadge.AddToClassList("dqa-badge--ok");
            }
            else if (Application.isPlaying)
            {
                _connectionBadge.text = "Play Mode · Standby";
                _connectionBadge.AddToClassList("dqa-badge--warn");
            }
            else
            {
                _connectionBadge.text = hasSceneController
                    ? "Edit Mode · Controller Ready"
                    : "Edit Mode · Preview";
                _connectionBadge.AddToClassList("dqa-badge--info");
            }

            if (_toggleInGameButton != null)
                _toggleInGameButton.SetEnabled(Application.isPlaying && DevConsoleController.Instance != null);

            if (_addControllerButton != null)
                _addControllerButton.text = hasSceneController ? "Select DevConsoleController" : "Add DevConsoleController";
        }

        private void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            EditorApplication.delayCall += () =>
            {
                if (this == null) return;
                RebindActiveController();
                if (_activeTab == MainTab.DebugConsole)
                    RefreshConsoleViews();
                else
                    RefreshConnectionBadge();
            };
        }

        private void OnHierarchyChanged()
        {
            RebindActiveController();
            RefreshConnectionBadge();
        }

        private void RebindActiveController()
        {
            var active = Application.isPlaying ? DevConsoleController.Instance : null;
            if (_boundController == active) return;

            UnbindActiveController();
            _boundController = active;
            if (_boundController != null)
                _boundController.OutputChanged += OnControllerOutputChanged;
        }

        private void UnbindActiveController()
        {
            if (_boundController != null)
            {
                _boundController.OutputChanged -= OnControllerOutputChanged;
                _boundController = null;
            }
        }

        private void OnControllerOutputChanged()
        {
            if (_activeTab == MainTab.DebugConsole)
                RefreshOutput();
            RefreshConnectionBadge();
        }

        private void SetStatus(string message)
        {
            if (_statusLabel != null)
                _statusLabel.text = message;
        }

        private static BugReporterConfig FindDefaultConfig()
        {
            var res = Resources.Load<BugReporterConfig>("BugReporterConfig");
            if (res != null) return res;

            string[] guids = AssetDatabase.FindAssets("t:BugReporterConfig");
            if (guids.Length > 0)
            {
                return AssetDatabase.LoadAssetAtPath<BugReporterConfig>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }
            return null;
        }

        private static string ResolveEffectiveReportsDirectory(BugReporterConfig config)
        {
            return config != null
                ? config.GetEffectiveOutputDirectory()
                : Path.Combine(Application.persistentDataPath, "BugReports");
        }

        private static Label MakeSectionTitle(string text)
        {
            var lbl = new Label(text);
            lbl.AddToClassList("dqa-section-title");
            return lbl;
        }

        private static Label MakeMonoLine(string text)
        {
            var lbl = new Label(text ?? string.Empty);
            lbl.AddToClassList("dqa-mono");
            return lbl;
        }

        private static Label MakeFixedCell(string text, float width)
        {
            var lbl = new Label(text ?? string.Empty);
            lbl.AddToClassList("dqa-mono");
            lbl.style.width = width;
            lbl.style.marginRight = 6f;
            return lbl;
        }

        private static void AddKpi(VisualElement parent, string label, string value)
        {
            var box = new VisualElement();
            box.AddToClassList("dqa-kpi");
            var l = new Label(label);
            l.AddToClassList("dqa-kpi-label");
            var v = new Label(value);
            v.AddToClassList("dqa-kpi-value");
            box.Add(l);
            box.Add(v);
            parent.Add(box);
        }

        private static void AttachStyles(VisualElement target)
        {
            const string pkgPath = "Packages/com.haruchanz64.diagnostics/Editor/UI/DevQAWorkbenchStyles.uss";
            var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(pkgPath);
            if (sheet == null)
            {
                string[] guids = AssetDatabase.FindAssets("DevQAWorkbenchStyles t:StyleSheet");
                if (guids.Length > 0)
                {
                    sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(AssetDatabase.GUIDToAssetPath(guids[0]));
                }
            }
            if (sheet != null)
                target.styleSheets.Add(sheet);
        }
    }
}
