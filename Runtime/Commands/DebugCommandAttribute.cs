using System;

namespace Haru.Diagnostics.Commands
{
    /// <summary>
    /// Marks a static or instance method for discovery and registration by <see cref="Console.DebugCommandRegistry"/>.
    /// Supported method signatures: <c>void()</c>, <c>void(string[])</c>, or <c>void(T1, ...)</c> using primitive,
    /// string, <c>Vector2</c>, <c>Vector3</c>, <c>Color</c>, or enum parameters.
    /// Always compiles cleanly in release builds even when command execution is stripped.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class DebugCommandAttribute : Attribute
    {
        /// <summary>
        /// Gets the unique, case-insensitive command identifier.
        /// </summary>
        public string CommandId { get; }

        /// <summary>
        /// Gets the human-readable description shown in help output and the Editor workbench catalog.
        /// </summary>
        public string Description { get; }

        /// <summary>
        /// Gets the usage format string, or <see cref="CommandId"/> when no explicit format was provided.
        /// </summary>
        public string Format { get; }

        /// <summary>
        /// Initializes a <see cref="DebugCommandAttribute"/> with command metadata.
        /// </summary>
        /// <param name="commandId">Non-empty unique identifier for the command.</param>
        /// <param name="description">Optional summary shown in help output.</param>
        /// <param name="format">Optional usage string; when omitted, parameters are auto-formatted during registration.</param>
        public DebugCommandAttribute(string commandId, string description = "", string format = null)
        {
            if (string.IsNullOrWhiteSpace(commandId))
            {
                throw new ArgumentException("Command ID cannot be null or whitespace.", nameof(commandId));
            }

            CommandId = commandId;
            Description = description ?? string.Empty;
            Format = string.IsNullOrWhiteSpace(format) ? commandId : format;
        }
    }
}
