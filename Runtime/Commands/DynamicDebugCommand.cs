using System;

namespace Haru.Diagnostics.Commands
{
    /// <summary>
    /// Debug command that forwards tokenized arguments as a raw <see cref="string"/> array.
    /// </summary>
    public class DynamicDebugCommand : DebugCommandBase
    {
        private readonly Action<string[]> _command;

        /// <summary>
        /// Creates a command that takes dynamic parameters as strings.
        /// </summary>
        /// <param name="commandId">The unique identifier of the command.</param>
        /// <param name="commandDescription">A brief summary of what the command does.</param>
        /// <param name="commandFormat">The string that shows how the command is typed.</param>
        /// <param name="command">The non-null callback receiving tokenized string arguments.</param>
        public DynamicDebugCommand(string commandId, string commandDescription, string commandFormat, Action<string[]> command)
            : base(commandId, commandDescription, commandFormat)
        {
            _command = command ?? throw new ArgumentNullException(nameof(command));
        }

        /// <summary>
        /// Invokes the underlying callback with the provided arguments, normalizing <c>null</c> to an empty array.
        /// </summary>
        /// <param name="args">Arguments to pass to the command callback.</param>
        public void Invoke(params string[] args)
        {
            _command.Invoke(args ?? Array.Empty<string>());
        }

        /// <summary>
        /// Executes the callback with the tokenized arguments.
        /// </summary>
        /// <param name="args">Tokenized arguments; <c>null</c> is normalized to an empty array.</param>
        /// <param name="error">Always set to <c>null</c>.</param>
        /// <returns>Always <c>true</c>.</returns>
        public override bool TryExecute(string[] args, out string error)
        {
            Invoke(args ?? Array.Empty<string>());
            error = null;
            return true;
        }
    }
}
