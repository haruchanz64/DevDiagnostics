using System;
using System.Collections.Generic;
using Haru.Diagnostics.BugReporting;
using Haru.Diagnostics.Commands;
using UnityEngine;

namespace Haru.Diagnostics.Console
{
    /// <summary>
    /// Persistent singleton <see cref="MonoBehaviour"/> that hosts the zero-prefab in-game IMGUI debug console,
    /// manages command discovery and history, and maintains the console output buffer.
    /// <para>
    /// Active in Editor and Development builds (or when <c>DEVQA_ALLOW_COMMANDS_IN_RELEASE</c> is defined).
    /// In non-development release builds, runtime execution, discovery, and overlay rendering are stripped while
    /// all public APIs remain safely compilable.
    /// </para>
    /// </summary>
    public class DevConsoleController : MonoBehaviour
    {
        [SerializeField] private bool showConsole;
        [SerializeField] private bool showHelp;
        [SerializeField] private KeyCode toggleHotkey = KeyCode.BackQuote;
        [SerializeField] private string commandInput = string.Empty;
#pragma warning disable CS0414
        [SerializeField] private int maxOutputLines = 100;
#pragma warning restore CS0414
        [SerializeField] private int maxHistoryEntries = 50;

        private string _lastCommandInput = string.Empty;
        private Vector2 _helpScroll;
        private Vector2 _outputScroll;

        private DebugCommandRegistry _registry = new DebugCommandRegistry();
        private static DebugCommandRegistry _staticRegistry = new DebugCommandRegistry();
        private CommandHistory _history;

        [SerializeField] private List<string> commandListSuggestions = new List<string>();
        [SerializeField] private int selectedCommandListSuggestionIndex;

        private readonly List<string> _outputLines = new List<string>();
        private const float LineHeight = 20f;
        private const float BoxPadding = 10f;
        private const float MaxOutputBoxHeight = 180f;

        private bool _moveCaretToEnd;
        private bool _commandsInitialized;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
        private int _lastSubmitFrame = -1;
        private int _lastAutoCompleteFrame = -1;
#endif

        /// <summary>
        /// Gets whether the Debug Console and Command System are active in the current build configuration
        /// (<c>UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE</c>).
        /// </summary>
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
        public static bool IsConsoleEnabledInCurrentBuild => true;
#else
        public static bool IsConsoleEnabledInCurrentBuild => false;
#endif

        /// <summary>
        /// Gets the active persistent <see cref="DevConsoleController"/> instance in Play Mode, or <c>null</c> if none is initialized.
        /// </summary>
        public static DevConsoleController Instance { get; private set; }

        /// <summary>
        /// Gets whether the in-game IMGUI debug console overlay is currently visible.
        /// </summary>
        public bool IsConsoleOpen => showConsole;

        /// <summary>
        /// Gets or sets the keyboard shortcut that toggles the in-game debug console overlay.
        /// </summary>
        public KeyCode ToggleHotkey
        {
            get => toggleHotkey;
            set => toggleHotkey = value;
        }

        /// <summary>
        /// Gets the command registry owned by this controller instance.
        /// </summary>
        public DebugCommandRegistry Registry => _registry;

        /// <summary>
        /// Gets the command history buffer owned by this controller instance.
        /// </summary>
        public CommandHistory History => _history ??= new CommandHistory(Mathf.Max(1, maxHistoryEntries));

        /// <summary>
        /// Gets the read-only list of lines currently stored in the console output buffer.
        /// </summary>
        public IReadOnlyList<string> OutputLines => _outputLines;

#pragma warning disable CS0067
        /// <summary>
        /// Raised whenever lines are appended to or cleared from <see cref="OutputLines"/>.
        /// </summary>
        public event Action OutputChanged;
#pragma warning restore CS0067

        /// <summary>
        /// Returns all commands currently registered in the shared static registry.
        /// </summary>
        /// <returns>Read-only list of registered commands.</returns>
        public static IReadOnlyList<DebugCommandBase> GetAllCommands() => _staticRegistry.Commands;

        /// <summary>
        /// Registers a command on the active <see cref="Instance"/>, or queues it in the static registry if called before <see cref="DevConsoleController"/> starts.
        /// No-op in non-development release builds unless <c>DEVQA_ALLOW_COMMANDS_IN_RELEASE</c> is defined.
        /// </summary>
        /// <param name="command">Non-null command definition to register.</param>
        /// <param name="overwriteExisting">When <c>true</c>, replaces any existing command with the same ID.</param>
        /// <returns><c>true</c> if the command was registered or replaced; otherwise <c>false</c>.</returns>
        public static bool RegisterCommand(DebugCommandBase command, bool overwriteExisting = true)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
            if (Instance != null)
            {
                return Instance._registry.Register(command, overwriteExisting);
            }

            return _staticRegistry.Register(command, overwriteExisting);
#else
            return false;
#endif
        }

        /// <summary>
        /// Unregisters a command by its case-insensitive ID from the active <see cref="Instance"/> or static registry.
        /// </summary>
        /// <param name="commandId">Identifier of the command to remove.</param>
        /// <returns><c>true</c> if a matching command was found and removed; otherwise <c>false</c>.</returns>
        public static bool UnregisterCommand(string commandId)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
            if (Instance != null)
            {
                return Instance._registry.Unregister(commandId);
            }

            return _staticRegistry.Unregister(commandId);
#else
            return false;
#endif
        }

        /// <summary>
        /// Captures a serializable <see cref="ConsoleSnapshot"/> containing the current command history and console output lines
        /// for attachment to bug report bundles. Returns <c>null</c> if no console activity exists.
        /// </summary>
        public static ConsoleSnapshot CaptureConsoleSnapshot()
        {
            if (Instance == null)
                return null;

            return Instance.BuildConsoleSnapshot();
        }

        /// <summary>
        /// Builds a serializable <see cref="ConsoleSnapshot"/> from this controller's history and output buffers.
        /// </summary>
        public ConsoleSnapshot BuildConsoleSnapshot()
        {
            var snapshot = new ConsoleSnapshot();
            if (_history != null && _history.Entries != null)
            {
                for (int i = 0; i < _history.Entries.Count; i++)
                    snapshot.commandHistory.Add(_history.Entries[i]);
            }

            for (int i = 0; i < _outputLines.Count; i++)
                snapshot.outputLines.Add(_outputLines[i]);

            return snapshot.HasEntries ? snapshot : null;
        }

        /// <summary>
        /// Resets static singleton and registry references on subsystem registration so Enter Play Mode without Domain Reload starts cleanly.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            _staticRegistry = new DebugCommandRegistry();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
        /// <summary>
        /// Automatically spawns a persistent <see cref="DevConsoleController"/> after scene load in Editor/Development builds
        /// unless one already exists in the scene or auto-initialization is disabled in <c>Resources/BugReporterConfig</c>.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance != null)
                return;

            BugReporterConfig config = Resources.Load<BugReporterConfig>("BugReporterConfig");
            if (config != null && !config.autoInitializeConsoleOnPlay)
                return;

            var existing = FindAnyObjectByType<DevConsoleController>(FindObjectsInactive.Include);
            if (existing != null)
                return;

            var controller = EnsureInstance();
            if (controller != null && config != null)
            {
                controller.toggleHotkey = config.consoleToggleHotkey;
            }
        }
#endif

        /// <summary>
        /// Returns the active <see cref="DevConsoleController"/> singleton, creating a persistent zero-prefab instance if needed.
        /// Returns <c>null</c> in non-development release builds unless <c>DEVQA_ALLOW_COMMANDS_IN_RELEASE</c> is defined.
        /// </summary>
        public static DevConsoleController EnsureInstance()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
            if (Instance != null)
                return Instance;

            var go = new GameObject("[Haru.Diagnostics.DevConsole]");
            DontDestroyOnLoad(go);
            return go.AddComponent<DevConsoleController>();
#else
            return null;
#endif
        }

        private void Awake()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            _history = new CommandHistory(Mathf.Max(1, maxHistoryEntries));
#else
            showConsole = false;
            enabled = false;
#endif
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Start()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
            commandInput = string.Empty;
            _lastCommandInput = string.Empty;
            InitializeCommands();
#endif
        }

        private void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
            if (!_commandsInitialized)
            {
                InitializeCommands();
            }

            if (BugReporter.IsOpen)
                return;

            if (!DevQAInputHooks.IsInputSystemBridgeActive &&
                toggleHotkey != KeyCode.None &&
                DevQAInputHooks.WasKeyPressedThisFrame(toggleHotkey))
            {
                ToggleConsole();
            }
#endif
        }

        /// <summary>
        /// Renders the in-game IMGUI console input field, optional help panel, autocomplete suggestions, and scrollable output log,
        /// and intercepts keyboard navigation keys while the console is open.
        /// </summary>
        private void OnGUI()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
            if (!showConsole || BugReporter.IsOpen) return;

            var currentEvent = Event.current;
            if (currentEvent != null && currentEvent.type == EventType.KeyDown)
            {
                bool isToggleChar = toggleHotkey == KeyCode.BackQuote &&
                                    (currentEvent.character == '`' || currentEvent.character == '~');
                if ((toggleHotkey != KeyCode.None && currentEvent.keyCode == toggleHotkey) || isToggleChar)
                {
                    currentEvent.Use();
                    return;
                }

                if (currentEvent.keyCode == KeyCode.Escape)
                {
                    CloseConsole();
                    currentEvent.Use();
                    return;
                }

                if (currentEvent.keyCode == KeyCode.Tab)
                {
                    TriggerAutoComplete();
                    currentEvent.Use();
                }
                else if (currentEvent.keyCode == KeyCode.Return || currentEvent.keyCode == KeyCode.KeypadEnter)
                {
                    TriggerSubmit();
                    currentEvent.Use();
                }
                else if (currentEvent.keyCode == KeyCode.UpArrow)
                {
                    NavigateHistory(previous: true);
                    currentEvent.Use();
                }
                else if (currentEvent.keyCode == KeyCode.DownArrow)
                {
                    NavigateHistory(previous: false);
                    currentEvent.Use();
                }
            }

            var previousBackgroundColor = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.08f, 0.09f, 0.11f, 0.94f);

            try
            {
                var yPosition = 0f;

                if (showHelp && _registry.Count > 0)
                {
                    var commands = _registry.Commands;
                    GUI.Box(new Rect(0, yPosition, Screen.width, 100f), string.Empty);
                    var viewPort = new Rect(0, 0, Screen.width - 30f, LineHeight * commands.Count);
                    _helpScroll = GUI.BeginScrollView(new Rect(0, yPosition + 5f, Screen.width, 90f), _helpScroll, viewPort);

                    for (var i = 0; i < commands.Count; i++)
                    {
                        var commandBase = commands[i];
                        if (commandBase == null) continue;

                        var label = $"{commandBase.commandFormat} - {commandBase.commandDescription}";
                        GUI.Label(new Rect(5f, LineHeight * i, viewPort.width - 10f, LineHeight), label);
                    }

                    GUI.EndScrollView();
                    yPosition += 100f;
                }

                GUI.Box(new Rect(0, yPosition, Screen.width, 30f), string.Empty);

                GUI.SetNextControlName("DevQAConsoleInput");
                var newCommandInput = GUI.TextField(
                    new Rect(10f, yPosition + 5f, Screen.width - 20f, LineHeight),
                    commandInput ?? string.Empty);
                GUI.FocusControl("DevQAConsoleInput");

                if (newCommandInput != commandInput)
                {
                    commandInput = newCommandInput;
                    if (commandInput != _lastCommandInput)
                    {
                        _lastCommandInput = commandInput;
                        _history?.ResetNavigation();
                        UpdateCommandSuggestions();
                    }
                }

                if (_moveCaretToEnd)
                {
                    var textEditor = (TextEditor)GUIUtility.GetStateObject(typeof(TextEditor), GUIUtility.keyboardControl);
                    if (textEditor != null)
                    {
                        var length = commandInput?.Length ?? 0;
                        textEditor.cursorIndex = textEditor.selectIndex = length;
                    }

                    _moveCaretToEnd = false;
                }

                var suggestionBoxHeight = 0f;
                if (commandListSuggestions != null && commandListSuggestions.Count > 0)
                {
                    suggestionBoxHeight = LineHeight * commandListSuggestions.Count + BoxPadding;
                    GUI.Box(new Rect(10f, yPosition + 30f, Screen.width - 20f, suggestionBoxHeight), string.Empty);

                    for (var i = 0; i < commandListSuggestions.Count; i++)
                    {
                        var prefix = i == selectedCommandListSuggestionIndex ? "> " : string.Empty;
                        GUI.Label(
                            new Rect(15f, yPosition + 35f + (LineHeight * i), Screen.width - 30f, LineHeight),
                            prefix + commandListSuggestions[i]);
                    }
                }

                if (_outputLines.Count > 0)
                {
                    var contentHeight = LineHeight * _outputLines.Count;
                    var outputBoxHeight = Mathf.Min(MaxOutputBoxHeight, contentHeight + BoxPadding);
                    var outputTop = yPosition + 35f + suggestionBoxHeight;
                    GUI.Box(new Rect(10f, outputTop, Screen.width - 20f, outputBoxHeight), string.Empty);

                    var viewRect = new Rect(0, 0, Screen.width - 45f, contentHeight);
                    _outputScroll = GUI.BeginScrollView(
                        new Rect(15f, outputTop + 5f, Screen.width - 30f, outputBoxHeight - BoxPadding),
                        _outputScroll,
                        viewRect);

                    for (var i = 0; i < _outputLines.Count; i++)
                    {
                        GUI.Label(new Rect(0, LineHeight * i, viewRect.width, LineHeight), _outputLines[i]);
                    }

                    GUI.EndScrollView();
                }
            }
            finally
            {
                GUI.backgroundColor = previousBackgroundColor;
            }
#endif
        }

        /// <summary>
        /// Toggles visibility of the in-game IMGUI debug console overlay.
        /// Ignored while the Bug Reporter overlay is open or when disabled in release builds.
        /// </summary>
        public void ToggleConsole()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
            if (BugReporter.IsOpen) return;
            showConsole = !showConsole;
#endif
        }

        /// <summary>
        /// Opens the in-game IMGUI debug console overlay.
        /// </summary>
        public void OpenConsole()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
            if (BugReporter.IsOpen) return;
            showConsole = true;
#endif
        }

        /// <summary>
        /// Closes the in-game IMGUI debug console overlay.
        /// </summary>
        public void CloseConsole()
        {
            showConsole = false;
        }

        /// <summary>
        /// Submits the current input text when the console is open (deduplicated per frame so IMGUI and Input System hooks never double-fire).
        /// </summary>
        public void TriggerSubmit()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
            if (!showConsole || BugReporter.IsOpen) return;
            if (_lastSubmitFrame == Time.frameCount) return;
            _lastSubmitFrame = Time.frameCount;

            ExecuteCommand(commandInput);
            commandInput = string.Empty;
            _lastCommandInput = string.Empty;
            commandListSuggestions?.Clear();
            selectedCommandListSuggestionIndex = 0;
#endif
        }

        /// <summary>
        /// Cycles autocomplete suggestions for the current input text (deduplicated per frame).
        /// </summary>
        public void TriggerAutoComplete()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
            if (!showConsole || BugReporter.IsOpen || commandListSuggestions == null || commandListSuggestions.Count == 0) return;
            if (_lastAutoCompleteFrame == Time.frameCount) return;
            _lastAutoCompleteFrame = Time.frameCount;

            if (selectedCommandListSuggestionIndex < 0 || selectedCommandListSuggestionIndex >= commandListSuggestions.Count)
            {
                selectedCommandListSuggestionIndex = 0;
            }

            commandInput = commandListSuggestions[selectedCommandListSuggestionIndex];
            _lastCommandInput = commandInput;
            selectedCommandListSuggestionIndex = (selectedCommandListSuggestionIndex + 1) % commandListSuggestions.Count;

            _moveCaretToEnd = true;
#endif
        }

        /// <summary>
        /// Executes a raw command line through the active registry, recording it in history and writing echoed input and any errors to the output buffer.
        /// </summary>
        /// <param name="inputLine">Raw command line containing a command ID and optional arguments.</param>
        /// <returns>Structured <see cref="CommandExecutionResult"/> describing the outcome.</returns>
        public CommandExecutionResult ExecuteCommand(string inputLine)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
            if (!_commandsInitialized)
            {
                InitializeCommands();
            }

            if (string.IsNullOrWhiteSpace(inputLine))
            {
                return new CommandExecutionResult(CommandExecutionStatus.EmptyInput, string.Empty);
            }

            History.Push(inputLine);
            LogOutput($"> {inputLine.Trim()}");

            var result = _registry.Execute(inputLine);
            if (!result.Succeeded && !string.IsNullOrEmpty(result.Message))
            {
                LogOutput($"[!] {result.Message}");
                Debug.LogWarning(result.Message);
            }

            return result;
#else
            return new CommandExecutionResult(
                CommandExecutionStatus.DisabledInReleaseBuild,
                string.Empty,
                "Debug commands are disabled in release builds.");
#endif
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
        private void NavigateHistory(bool previous)
        {
            if (_history == null) return;

            var entry = previous ? _history.NavigatePrevious() : _history.NavigateNext();
            if (entry == null) return;

            commandInput = entry;
            _lastCommandInput = commandInput;
            UpdateCommandSuggestions();
            _moveCaretToEnd = true;
        }

        private void UpdateCommandSuggestions()
        {
            if (commandListSuggestions == null)
            {
                commandListSuggestions = new List<string>();
            }
            else
            {
                commandListSuggestions.Clear();
            }

            selectedCommandListSuggestionIndex = 0;

            if (string.IsNullOrWhiteSpace(commandInput)) return;

            commandListSuggestions.AddRange(_registry.GetSuggestions(commandInput));
        }

        private void InitializeCommands()
        {
            // Preserve any commands registered programmatically before Start().
            var preRegistered = new List<DebugCommandBase>(_staticRegistry.Commands);

            _registry = new DebugCommandRegistry();
            _registry.DiscoverFromAssemblies(
                AppDomain.CurrentDomain.GetAssemblies(),
                warning => Debug.LogWarning($"[Haru.Diagnostics] {warning}"));

            foreach (var command in preRegistered)
            {
                _registry.Register(command, overwriteExisting: true);
            }

            _staticRegistry = _registry;
            _commandsInitialized = true;
        }
#endif

        /// <summary>
        /// Appends a line to the console output buffer (trimming oldest lines beyond <c>maxOutputLines</c>), scrolls to bottom, and raises <see cref="OutputChanged"/>.
        /// </summary>
        /// <param name="line">Text line to append; <c>null</c> is ignored.</param>
        public void LogOutput(string line)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
            if (line == null) return;

            _outputLines.Add(line);
            var limit = Mathf.Max(1, maxOutputLines);
            while (_outputLines.Count > limit)
            {
                _outputLines.RemoveAt(0);
            }

            _outputScroll.y = float.MaxValue;
            OutputChanged?.Invoke();
#endif
        }

        /// <summary>
        /// Clears all lines from the console output buffer, resets scroll position, and raises <see cref="OutputChanged"/>.
        /// </summary>
        public void ClearOutput()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
            _outputLines.Clear();
            _outputScroll = Vector2.zero;
            OutputChanged?.Invoke();
#endif
        }

        /// <summary>
        /// Appends a batch of formatted help lines to the console output buffer via <see cref="LogOutput"/>.
        /// </summary>
        /// <param name="outputLines">Lines to print; <c>null</c> is ignored.</param>
        public void DisplayHelpOutput(List<string> outputLines)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
            if (outputLines == null) return;

            foreach (var line in outputLines)
            {
                LogOutput(line);
            }
#endif
        }
    }
}
