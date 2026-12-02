using System;

namespace Haru.Diagnostics.Commands
{
    /// <summary>
    /// Parameterless debug command that invokes an <see cref="Action"/> delegate.
    /// </summary>
    public class DebugCommand : DebugCommandBase
    {
        private readonly Action _command;

        /// <summary>
        /// Creates a debug command with no parameters.
        /// </summary>
        /// <param name="commandId">The unique identifier of the command.</param>
        /// <param name="commandDescription">A brief summary of what the command does.</param>
        /// <param name="commandFormat">The string that shows how the command is typed.</param>
        /// <param name="command">The non-null callback to execute when the command is called.</param>
        public DebugCommand(string commandId, string commandDescription, string commandFormat, Action command)
            : base(commandId, commandDescription, commandFormat)
        {
            _command = command ?? throw new ArgumentNullException(nameof(command));
        }

        /// <summary>
        /// Invokes the underlying callback directly.
        /// </summary>
        public void Invoke()
        {
            _command.Invoke();
        }

        /// <summary>
        /// Executes the parameterless callback, ignoring any supplied arguments.
        /// </summary>
        /// <param name="args">Ignored by parameterless commands.</param>
        /// <param name="error">Always set to <c>null</c>.</param>
        /// <returns>Always <c>true</c>.</returns>
        public override bool TryExecute(string[] args, out string error)
        {
            Invoke();
            error = null;
            return true;
        }
    }
}
