using Haru.Diagnostics.Console;

namespace Haru.Diagnostics.Commands
{
    /// <summary>
    /// Built-in provider registering the <c>clear</c> command, which empties the active <see cref="DevConsoleController"/> output buffer.
    /// </summary>
    public sealed class ClearCommand : IDebugCommandProvider
    {
        /// <inheritdoc/>
        public DebugCommandBase GetCommand()
        {
            return new DebugCommand("clear", "Clears the console output buffer", "clear", () =>
            {
                DevConsoleController.Instance?.ClearOutput();
            });
        }
    }
}
