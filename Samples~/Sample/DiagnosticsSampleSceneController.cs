using System.Collections.Generic;
using Diagnostics.BugReporting;
using Diagnostics.Commands;
using Diagnostics.Console;
using UnityEngine;

namespace Diagnostics.Samples.SampleScene
{
    /// <summary>
    /// Interactive Play Mode driver for <see cref="BugReporter"/> and <see cref="DevConsoleController"/>
    /// with custom diagnostics context and sample runtime commands.
    /// </summary>
    public sealed class DiagnosticsSampleSceneController : MonoBehaviour, IBugContextProvider
    {
        [SerializeField] private int playerHealth = 100;
        [SerializeField] private string currentArea = "SampleArena";

        public string SectionName => "Sample Gameplay State";

        private void OnEnable()
        {
            BugReporter.RegisterContextProvider(this);
            DevConsoleController.RegisterCommand(new DebugCommand<int>(
                commandId: "sample_hp",
                commandDescription: "Sets the sample player's health.",
                commandFormat: "sample_hp <value>",
                command: hp =>
                {
                    playerHealth = Mathf.Max(0, hp);
                    DevConsoleController.Instance?.LogOutput($"[Sample] Player health set to {playerHealth}.");
                }));
        }

        private void OnDisable()
        {
            BugReporter.UnregisterContextProvider(this);
            DevConsoleController.UnregisterCommand("sample_hp");
        }

        public void PopulateContext(IDictionary<string, string> target)
        {
            target["Player Health"] = playerHealth.ToString();
            target["Current Area"] = currentArea;
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(16f, 16f, 360f, 190f), "Diagnostics Sample Scene", GUI.skin.window);
            GUILayout.Label($"Player HP: {playerHealth} | Area: {currentArea}");
            GUILayout.Label("Try command 'sample_hp 50' in the Dev Console.");
            GUILayout.Space(6f);

            if (GUILayout.Button("Toggle Dev Console"))
            {
                DevConsoleController.EnsureInstance().ToggleConsole();
            }

            if (GUILayout.Button("Toggle Bug Reporter"))
            {
                BugReporter.Toggle();
            }

            if (GUILayout.Button("Log Test Warning"))
            {
                Debug.LogWarning("[DiagnosticsSample] Sample warning logged for bug report capture.");
            }

            GUILayout.EndArea();
        }
    }
}
