using System;
using System.Globalization;
using UnityEngine;

namespace Haru.Diagnostics.Commands
{
    /// <summary>
    /// Helper for converting string command arguments into strongly typed values using invariant culture.
    /// Supports <see cref="string"/>, <see cref="int"/>, <see cref="float"/>, <see cref="double"/>,
    /// <see cref="bool"/>, <see cref="Vector2"/>, <see cref="Vector3"/>, <see cref="Color"/>, and enum types.
    /// </summary>
    public static class CommandArgumentParser
    {
        /// <summary>
        /// Attempts to convert a raw argument token into an instance of <paramref name="targetType"/>.
        /// Booleans accept <c>true</c>, <c>false</c>, <c>1</c>, or <c>0</c>; vectors accept comma-separated floats
        /// (<c>1,2</c> or <c>1,2,3</c>); colors accept HTML hex/named strings (<c>#FF00AA</c>, <c>red</c>) or comma-separated RGBA floats;
        /// enums are matched case-insensitively.
        /// </summary>
        /// <param name="raw">Raw token text to parse.</param>
        /// <param name="targetType">Expected CLR destination type.</param>
        /// <param name="value">Converted value when parsing succeeds; otherwise <c>null</c>.</param>
        /// <param name="error">Human-readable failure description when parsing fails; otherwise <c>null</c>.</param>
        /// <returns><c>true</c> if conversion succeeded; otherwise <c>false</c>.</returns>
        public static bool TryConvert(string raw, Type targetType, out object value, out string error)
        {
            value = null;
            error = null;

            if (targetType == typeof(string))
            {
                value = raw ?? string.Empty;
                return true;
            }

            if (targetType == typeof(int))
            {
                if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                {
                    value = parsed;
                    return true;
                }

                error = $"Expected integer, got '{raw}'.";
                return false;
            }

            if (targetType == typeof(float))
            {
                if (float.TryParse(raw, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsed))
                {
                    value = parsed;
                    return true;
                }

                error = $"Expected float, got '{raw}'.";
                return false;
            }

            if (targetType == typeof(double))
            {
                if (double.TryParse(raw, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsed))
                {
                    value = parsed;
                    return true;
                }

                error = $"Expected number, got '{raw}'.";
                return false;
            }

            if (targetType == typeof(bool))
            {
                if (bool.TryParse(raw, out var parsed))
                {
                    value = parsed;
                    return true;
                }

                if (raw == "1")
                {
                    value = true;
                    return true;
                }

                if (raw == "0")
                {
                    value = false;
                    return true;
                }

                error = $"Expected boolean (true/false/1/0), got '{raw}'.";
                return false;
            }

            if (targetType == typeof(Vector2))
            {
                if (TryParseFloatComponents(raw, 2, out var c))
                {
                    value = new Vector2(c[0], c[1]);
                    return true;
                }

                error = $"Expected Vector2 (x,y), got '{raw}'.";
                return false;
            }

            if (targetType == typeof(Vector3))
            {
                if (TryParseFloatComponents(raw, 3, out var c))
                {
                    value = new Vector3(c[0], c[1], c[2]);
                    return true;
                }

                error = $"Expected Vector3 (x,y,z), got '{raw}'.";
                return false;
            }

            if (targetType == typeof(Color))
            {
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    string trimmed = raw.Trim();
                    if (ColorUtility.TryParseHtmlString(trimmed, out var htmlColor))
                    {
                        value = htmlColor;
                        return true;
                    }

                    if (TryParseFloatComponents(trimmed, 4, out var rgba))
                    {
                        value = new Color(rgba[0], rgba[1], rgba[2], rgba[3]);
                        return true;
                    }

                    if (TryParseFloatComponents(trimmed, 3, out var rgb))
                    {
                        value = new Color(rgb[0], rgb[1], rgb[2], 1f);
                        return true;
                    }
                }

                error = $"Expected Color (#RRGGBB, named color, or r,g,b[,a]), got '{raw}'.";
                return false;
            }

            if (targetType.IsEnum)
            {
                if (Enum.TryParse(targetType, raw, ignoreCase: true, out var parsed))
                {
                    value = parsed;
                    return true;
                }

                error = $"Expected {targetType.Name} ({string.Join(", ", Enum.GetNames(targetType))}), got '{raw}'.";
                return false;
            }

            error = $"Unsupported parameter type '{targetType.Name}'.";
            return false;
        }

        private static bool TryParseFloatComponents(string raw, int expectedCount, out float[] values)
        {
            values = null;
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            string trimmed = raw.Trim();
            if (trimmed.StartsWith("(", StringComparison.Ordinal) && trimmed.EndsWith(")", StringComparison.Ordinal))
            {
                trimmed = trimmed.Substring(1, trimmed.Length - 2);
            }

            string[] parts = trimmed.Split(',');
            if (parts.Length != expectedCount)
                return false;

            var parsed = new float[expectedCount];
            for (int i = 0; i < expectedCount; i++)
            {
                if (!float.TryParse(parts[i].Trim(), NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out parsed[i]))
                    return false;
            }

            values = parsed;
            return true;
        }
    }

    /// <summary>
    /// Debug command with one strongly typed parameter parsed via <see cref="CommandArgumentParser"/>.
    /// </summary>
    /// <typeparam name="T1">Type of the first argument.</typeparam>
    public class DebugCommand<T1> : DebugCommandBase
    {
        private readonly Action<T1> _command;

        /// <summary>
        /// Creates a single-parameter strongly typed debug command.
        /// </summary>
        /// <param name="commandId">The unique identifier of the command.</param>
        /// <param name="commandDescription">A brief summary of what the command does.</param>
        /// <param name="commandFormat">The string that shows how the command is typed.</param>
        /// <param name="command">The non-null callback invoked with the parsed argument.</param>
        public DebugCommand(string commandId, string commandDescription, string commandFormat, Action<T1> command)
            : base(commandId, commandDescription, commandFormat)
        {
            _command = command ?? throw new ArgumentNullException(nameof(command));
        }

        /// <summary>
        /// Invokes the underlying callback directly with a pre-typed argument.
        /// </summary>
        /// <param name="arg1">Typed argument passed to the callback.</param>
        public void Invoke(T1 arg1)
        {
            _command.Invoke(arg1);
        }

        /// <summary>
        /// Parses the first token in <paramref name="args"/> as <typeparamref name="T1"/> and invokes the callback.
        /// </summary>
        /// <param name="args">Tokenized string arguments; must contain at least one element.</param>
        /// <param name="error">Populated with a usage or conversion error message on failure; otherwise <c>null</c>.</param>
        /// <returns><c>true</c> if parsing and invocation succeeded; otherwise <c>false</c>.</returns>
        public bool TryInvoke(string[] args, out string error)
        {
            if (args == null || args.Length < 1)
            {
                error = $"Usage: {commandFormat}";
                return false;
            }

            if (!CommandArgumentParser.TryConvert(args[0], typeof(T1), out var arg1, out var parseError))
            {
                error = $"Argument 1 error: {parseError} Usage: {commandFormat}";
                return false;
            }

            _command.Invoke((T1)arg1);
            error = null;
            return true;
        }

        /// <inheritdoc/>
        public override bool TryExecute(string[] args, out string error) => TryInvoke(args, out error);
    }

    /// <summary>
    /// Debug command with two strongly typed parameters parsed via <see cref="CommandArgumentParser"/>.
    /// </summary>
    /// <typeparam name="T1">Type of the first argument.</typeparam>
    /// <typeparam name="T2">Type of the second argument.</typeparam>
    public class DebugCommand<T1, T2> : DebugCommandBase
    {
        private readonly Action<T1, T2> _command;

        /// <summary>
        /// Creates a two-parameter strongly typed debug command.
        /// </summary>
        /// <param name="commandId">The unique identifier of the command.</param>
        /// <param name="commandDescription">A brief summary of what the command does.</param>
        /// <param name="commandFormat">The string that shows how the command is typed.</param>
        /// <param name="command">The non-null callback invoked with the parsed arguments.</param>
        public DebugCommand(string commandId, string commandDescription, string commandFormat, Action<T1, T2> command)
            : base(commandId, commandDescription, commandFormat)
        {
            _command = command ?? throw new ArgumentNullException(nameof(command));
        }

        /// <summary>
        /// Invokes the underlying callback directly with pre-typed arguments.
        /// </summary>
        /// <param name="arg1">First typed argument.</param>
        /// <param name="arg2">Second typed argument.</param>
        public void Invoke(T1 arg1, T2 arg2)
        {
            _command.Invoke(arg1, arg2);
        }

        /// <summary>
        /// Parses the first two tokens in <paramref name="args"/> as <typeparamref name="T1"/> and <typeparamref name="T2"/> and invokes the callback.
        /// </summary>
        /// <param name="args">Tokenized string arguments; must contain at least two elements.</param>
        /// <param name="error">Populated with a usage or conversion error message on failure; otherwise <c>null</c>.</param>
        /// <returns><c>true</c> if parsing and invocation succeeded; otherwise <c>false</c>.</returns>
        public bool TryInvoke(string[] args, out string error)
        {
            if (args == null || args.Length < 2)
            {
                error = $"Usage: {commandFormat}";
                return false;
            }

            if (!CommandArgumentParser.TryConvert(args[0], typeof(T1), out var arg1, out var err1))
            {
                error = $"Argument 1 error: {err1} Usage: {commandFormat}";
                return false;
            }

            if (!CommandArgumentParser.TryConvert(args[1], typeof(T2), out var arg2, out var err2))
            {
                error = $"Argument 2 error: {err2} Usage: {commandFormat}";
                return false;
            }

            _command.Invoke((T1)arg1, (T2)arg2);
            error = null;
            return true;
        }

        /// <inheritdoc/>
        public override bool TryExecute(string[] args, out string error) => TryInvoke(args, out error);
    }

    /// <summary>
    /// Debug command with three strongly typed parameters parsed via <see cref="CommandArgumentParser"/>.
    /// </summary>
    /// <typeparam name="T1">Type of the first argument.</typeparam>
    /// <typeparam name="T2">Type of the second argument.</typeparam>
    /// <typeparam name="T3">Type of the third argument.</typeparam>
    public class DebugCommand<T1, T2, T3> : DebugCommandBase
    {
        private readonly Action<T1, T2, T3> _command;

        /// <summary>
        /// Creates a three-parameter strongly typed debug command.
        /// </summary>
        public DebugCommand(string commandId, string commandDescription, string commandFormat, Action<T1, T2, T3> command)
            : base(commandId, commandDescription, commandFormat)
        {
            _command = command ?? throw new ArgumentNullException(nameof(command));
        }

        /// <summary>
        /// Invokes the underlying callback directly with pre-typed arguments.
        /// </summary>
        public void Invoke(T1 arg1, T2 arg2, T3 arg3)
        {
            _command.Invoke(arg1, arg2, arg3);
        }

        /// <summary>
        /// Parses the first three tokens in <paramref name="args"/> as <typeparamref name="T1"/>, <typeparamref name="T2"/>, and <typeparamref name="T3"/> and invokes the callback.
        /// </summary>
        public bool TryInvoke(string[] args, out string error)
        {
            if (args == null || args.Length < 3)
            {
                error = $"Usage: {commandFormat}";
                return false;
            }

            if (!CommandArgumentParser.TryConvert(args[0], typeof(T1), out var arg1, out var err1))
            {
                error = $"Argument 1 error: {err1} Usage: {commandFormat}";
                return false;
            }

            if (!CommandArgumentParser.TryConvert(args[1], typeof(T2), out var arg2, out var err2))
            {
                error = $"Argument 2 error: {err2} Usage: {commandFormat}";
                return false;
            }

            if (!CommandArgumentParser.TryConvert(args[2], typeof(T3), out var arg3, out var err3))
            {
                error = $"Argument 3 error: {err3} Usage: {commandFormat}";
                return false;
            }

            _command.Invoke((T1)arg1, (T2)arg2, (T3)arg3);
            error = null;
            return true;
        }

        /// <inheritdoc/>
        public override bool TryExecute(string[] args, out string error) => TryInvoke(args, out error);
    }
}
