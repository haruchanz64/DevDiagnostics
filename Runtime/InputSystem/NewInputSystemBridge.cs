using Haru.Diagnostics.BugReporting;
using Haru.Diagnostics.Console;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
#endif

namespace Haru.Diagnostics.InputSystemBridge
{
    /// <summary>
    /// Automatically compiled only when <c>com.unity.inputsystem</c> is installed (<c>DEVQA_INPUT_SYSTEM</c>).
    /// Captures New Input System button and key presses as bug report breadcrumbs, listens for the configured
    /// Bug Reporter toggle hotkey, and drives Debug Console toggle, submit, and autocomplete hotkeys via <c>Keyboard.current</c>.
    /// </summary>
    internal sealed class NewInputSystemBridge : MonoBehaviour
    {
        private static NewInputSystemBridge _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }

        /// <summary>
        /// Spawns the persistent bridge GameObject after scene load to monitor Input System events.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
#if ENABLE_INPUT_SYSTEM
            if (_instance != null)
                return;

            var go = new GameObject("[Haru.Diagnostics.InputSystemBridge]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<NewInputSystemBridge>();
#endif
        }

#if ENABLE_INPUT_SYSTEM
        private void OnEnable()
        {
            DevQAInputHooks.IsInputSystemBridgeActive = true;
            InputSystem.onEvent += OnInputEvent;
        }

        private void OnDisable()
        {
            InputSystem.onEvent -= OnInputEvent;
            DevQAInputHooks.IsInputSystemBridgeActive = false;
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }

        /// <summary>
        /// Polls <see cref="Keyboard.current"/> for the configured Bug Reporter hotkey and Debug Console hotkeys.
        /// </summary>
        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null)
                return;

            // 1. Bug Reporter toggle hotkey (always active in all builds).
            BugReporterConfig config = BugReporter.ActiveConfig;
            KeyCode bugKeyCode = config != null ? config.toggleHotkey : KeyCode.F9;
            Key bugKey = MapKeyCode(bugKeyCode);
            if (bugKey != Key.None && kb[bugKey].wasPressedThisFrame)
            {
                BugReporter.Toggle();
                return;
            }

            // 2. Debug Console hotkeys (only in Editor / Development / opt-in builds, and never while Bug Reporter is open).
            if (!DevConsoleController.IsConsoleEnabledInCurrentBuild || BugReporter.IsOpen)
                return;

            DevConsoleController console = DevConsoleController.Instance;
            if (console == null)
                return;

            Key consoleKey = MapKeyCode(console.ToggleHotkey);
            if (consoleKey != Key.None && kb[consoleKey].wasPressedThisFrame)
            {
                console.ToggleConsole();
                return;
            }

            if (!console.IsConsoleOpen)
                return;

            if (kb.tabKey.wasPressedThisFrame)
            {
                console.TriggerAutoComplete();
            }
            else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            {
                console.TriggerSubmit();
            }
            else if (kb.escapeKey.wasPressedThisFrame)
            {
                console.CloseConsole();
            }
        }

        /// <summary>
        /// Inspects incoming Input System state events while overlays are closed and logs pressed button controls as breadcrumbs.
        /// </summary>
        private static void OnInputEvent(InputEventPtr eventPtr, InputDevice device)
        {
            if (BugReporter.IsOpen || device == null)
                return;

            if (DevConsoleController.Instance != null && DevConsoleController.Instance.IsConsoleOpen)
                return;

            if (!eventPtr.IsA<StateEvent>() && !eventPtr.IsA<DeltaStateEvent>())
                return;

            foreach (InputControl control in eventPtr.EnumerateChangedControls(device))
            {
                if (control is ButtonControl button && button.ReadValueFromEvent(eventPtr) > 0.5f)
                {
                    BugReporter.RecordInput(device.displayName, control.name, "Pressed", "1");
                }
            }
        }

        /// <summary>
        /// Maps common <see cref="KeyCode"/> values to New Input System <see cref="Key"/> values.
        /// Returns <see cref="Key.None"/> for <see cref="KeyCode.None"/> or unsupported codes.
        /// </summary>
        internal static Key MapKeyCode(KeyCode keyCode)
        {
            switch (keyCode)
            {
                case KeyCode.None: return Key.None;
                case KeyCode.F1: return Key.F1;
                case KeyCode.F2: return Key.F2;
                case KeyCode.F3: return Key.F3;
                case KeyCode.F4: return Key.F4;
                case KeyCode.F5: return Key.F5;
                case KeyCode.F6: return Key.F6;
                case KeyCode.F7: return Key.F7;
                case KeyCode.F8: return Key.F8;
                case KeyCode.F9: return Key.F9;
                case KeyCode.F10: return Key.F10;
                case KeyCode.F11: return Key.F11;
                case KeyCode.F12: return Key.F12;
                case KeyCode.BackQuote: return Key.Backquote;
                case KeyCode.Escape: return Key.Escape;
                case KeyCode.Tab: return Key.Tab;
                case KeyCode.Return: return Key.Enter;
                case KeyCode.KeypadEnter: return Key.NumpadEnter;
                case KeyCode.Insert: return Key.Insert;
                case KeyCode.Delete: return Key.Delete;
                case KeyCode.Home: return Key.Home;
                case KeyCode.End: return Key.End;
                case KeyCode.PageUp: return Key.PageUp;
                case KeyCode.PageDown: return Key.PageDown;
                case KeyCode.Pause: return Key.Pause;
                case KeyCode.Slash: return Key.Slash;
                case KeyCode.Backslash: return Key.Backslash;
                case KeyCode.Semicolon: return Key.Semicolon;
                case KeyCode.Quote: return Key.Quote;
                case KeyCode.LeftBracket: return Key.LeftBracket;
                case KeyCode.RightBracket: return Key.RightBracket;
                default: return Key.None;
            }
        }
#endif
    }
}
