using System.Collections.Generic;
using Haru.Diagnostics.Console;

namespace Haru.Diagnostics.Commands
{
    /// <summary>
    /// Built-in provider registering the <c>help</c> command, which prints all registered commands to the active <see cref="DevConsoleController"/>.
    /// </summary>
    public sealed class HelpCommand : IDebugCommandProvider
    {
        /// <inheritdoc/>
        public DebugCommandBase GetCommand()
        {
            return new DebugCommand("help", "Displays available commands", "help", () =>
            {
                var allCommands = DevConsoleController.GetAllCommands();
                var output = new List<string>
                {
                    "Available Commands:"
                };

                foreach (var commandBase in allCommands)
                {
                    if (commandBase != null)
                    {
                        output.Add($"- {commandBase.commandFormat} : {commandBase.commandDescription}");
                    }
                }

                DevConsoleController.Instance?.DisplayHelpOutput(output);
            });
        }
    }
}
