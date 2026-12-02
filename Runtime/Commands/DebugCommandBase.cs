using System;

namespace Haru.Diagnostics.Commands
{
    /// <summary>
    /// Base class for all debug commands stored and dispatched by <see cref="Console.DebugCommandRegistry"/>.
    /// </summary>
    public abstract class DebugCommandBase
    {
        private readonly string _commandId;
        private readonly string _commandDescription;
        private readonly string _commandFormat;

        /// <summary>
        /// Gets the unique, case-insensitive identifier used to invoke this command.
        /// </summary>
        public string commandId => _commandId;

        /// <summary>
        /// Gets the short summary displayed in help output and the Editor command catalog.
        /// </summary>
        public string commandDescription => _commandDescription;

        /// <summary>
        /// Gets the usage syntax shown in help output and argument validation errors.
        /// </summary>
        public string commandFormat => _commandFormat;

        /// <summary>
        /// Initializes common command metadata.
        /// </summary>
        /// <param name="commandId">Non-empty unique identifier for the command.</param>
        /// <param name="commandDescription">Brief summary of what the command does; <c>null</c> defaults to an empty string.</param>
        /// <param name="commandFormat">Usage string; null or whitespace defaults to <paramref name="commandId"/>.</param>
        protected DebugCommandBase(string commandId, string commandDescription, string commandFormat)
        {
            if (string.IsNullOrWhiteSpace(commandId))
            {
                throw new ArgumentException("Command ID cannot be null or whitespace.", nameof(commandId));
            }

            _commandId = commandId;
            _commandDescription = commandDescription ?? string.Empty;
            _commandFormat = string.IsNullOrWhiteSpace(commandFormat) ? commandId : commandFormat;
        }

        /// <summary>
        /// Executes the command with tokenized arguments. Override in custom subclasses to add custom dispatch.
        /// </summary>
        /// <param name="args">Tokenized arguments following the command identifier.</param>
        /// <param name="error">Populated with a usage or parsing error message when execution returns <c>false</c>.</param>
        /// <returns><c>true</c> if the command executed; <c>false</c> if argument validation or dispatch failed.</returns>
        public virtual bool TryExecute(string[] args, out string error)
        {
            error = $"Command '{_commandId}' does not support direct execution.";
            return false;
        }
    }
}
