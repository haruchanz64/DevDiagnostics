using System.Collections.Generic;
using Haru.Diagnostics.BugReporting;
using Haru.Diagnostics.Commands;
using Haru.Diagnostics.Console;
using UnityEngine;

namespace Haru.Diagnostics.Samples
{
    /// <summary>
    /// Combined Haru.Diagnostics sample demonstrating:
    /// <list type="bullet">
    /// <item>Attaching custom gameplay diagnostics via <see cref="IBugContextProvider"/>.</item>
    /// <item>Registering runtime commands via <see cref="DevConsoleController.RegisterCommand"/>.</item>
    /// <item>Defining auto-discovered static commands via <see cref="DebugCommandAttribute"/> (including <see cref="Vector3"/> and <see cref="Color"/>).</item>
    /// <item>Defining provider-based commands via <see cref="IDebugCommandProvider"/>.</item>
    /// </list>
    /// </summary>
    public sealed class DevQABasicIntegrationSample : MonoBehaviour, IBugContextProvider
    {
        [SerializeField] private int playerHealth = 100;
        [SerializeField] private string currentQuest = "Tutorial_01";
        [SerializeField] private Color debugTint = Color.white;

        /// <inheritdoc/>
        public string SectionName => "Gameplay State";

        private void OnEnable()
        {
            BugReporter.RegisterContextProvider(this);

            DevConsoleController.RegisterCommand(new DebugCommand<int>(
                commandId: "sample_set_hp",
                commandDescription: "Sets the sample player's health value.",
                commandFormat: "sample_set_hp <hp>",
                command: hp =>
                {
                    playerHealth = Mathf.Max(0, hp);
                    DevConsoleController.Instance?.LogOutput($"[Sample] Player health set to {playerHealth}.");
                }));

            DevConsoleController.RegisterCommand(new DebugCommand<Vector3>(
                commandId: "sample_tp",
                commandDescription: "Teleports the sample object to a Vector3 coordinate (x,y,z).",
                commandFormat: "sample_tp <x,y,z>",
                command: pos =>
                {
                    transform.position = pos;
                    DevConsoleController.Instance?.LogOutput($"[Sample] Teleported to {pos}.");
                }));

            DevConsoleController.RegisterCommand(new DebugCommand<Color>(
                commandId: "sample_tint",
                commandDescription: "Sets the sample debug tint using hex (#RRGGBB) or named color.",
                commandFormat: "sample_tint <color>",
                command: color =>
                {
                    debugTint = color;
                    DevConsoleController.Instance?.LogOutput($"[Sample] Debug tint updated to #{ColorUtility.ToHtmlStringRGBA(color)}.");
                }));
        }

        private void OnDisable()
        {
            BugReporter.UnregisterContextProvider(this);
            DevConsoleController.UnregisterCommand("sample_set_hp");
            DevConsoleController.UnregisterCommand("sample_tp");
            DevConsoleController.UnregisterCommand("sample_tint");
        }

        /// <inheritdoc/>
        public void PopulateContext(IDictionary<string, string> target)
        {
            target["Player Health"] = playerHealth.ToString();
            target["Current Quest"] = currentQuest;
            target["Player Position"] = transform.position.ToString("F2");
            target["Debug Tint"] = $"#{ColorUtility.ToHtmlStringRGBA(debugTint)}";
        }

        /// <summary>
        /// Example static command auto-discovered via <see cref="DebugCommandAttribute"/>.
        /// </summary>
        [DebugCommand("sample_quest", "Logs or updates a sample quest objective", "sample_quest <questId> [stage]")]
        public static void LogQuestProgress(string questId, int stage = 1)
        {
            string msg = $"[Sample] Quest '{questId}' advanced to stage {stage}.";
            Debug.Log(msg);
            DevConsoleController.Instance?.LogOutput(msg);
        }
    }

    /// <summary>
    /// Example <see cref="IDebugCommandProvider"/> auto-discovered by <see cref="DebugCommandRegistry"/>.
    /// </summary>
    public sealed class SampleGiveItemCommand : IDebugCommandProvider
    {
        /// <inheritdoc/>
        public DebugCommandBase GetCommand()
        {
            return new DynamicDebugCommand(
                commandId: "sample_give_item",
                commandDescription: "Grants a quantity of an item by ID.",
                commandFormat: "sample_give_item <itemId> [count]",
                command: args =>
                {
                    if (args.Length == 0)
                    {
                        DevConsoleController.Instance?.LogOutput("[!] Usage: sample_give_item <itemId> [count]");
                        return;
                    }

                    string itemId = args[0];
                    int count = args.Length > 1 && int.TryParse(args[1], out int parsed) ? parsed : 1;
                    string msg = $"[SampleGiveItemCommand] Granted {count}x '{itemId}'.";
                    Debug.Log(msg);
                    DevConsoleController.Instance?.LogOutput(msg);
                });
        }
    }
}
