using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Haru.Diagnostics.Commands;

namespace Haru.Diagnostics.Console
{
    /// <summary>
    /// Outcome classification returned when executing a command line through <see cref="DebugCommandRegistry"/>.
    /// </summary>
    public enum CommandExecutionStatus
    {
        /// <summary>Input was null, empty, or whitespace-only.</summary>
        EmptyInput,
        /// <summary>Command was found, arguments parsed cleanly, and execution completed without throwing.</summary>
        Success,
        /// <summary>No registered command matched the first token.</summary>
        UnknownCommand,
        /// <summary>Command matched, but required arguments were missing or failed type conversion.</summary>
        InvalidArguments,
        /// <summary>Command threw an unhandled exception during invocation.</summary>
        Exception,
        /// <summary>Debug commands are stripped/disabled in non-development release builds.</summary>
        DisabledInReleaseBuild
    }

    /// <summary>
    /// Structured result describing the outcome of <see cref="DebugCommandRegistry.Execute(string)"/>.
    /// </summary>
    public readonly struct CommandExecutionResult
    {
        /// <summary>
        /// Gets the execution outcome status.
        /// </summary>
        public CommandExecutionStatus Status { get; }

        /// <summary>
        /// Gets the matched command identifier, or the raw first token when unknown.
        /// </summary>
        public string CommandId { get; }

        /// <summary>
        /// Gets the diagnostic or error message associated with non-successful execution, or an empty string.
        /// </summary>
        public string Message { get; }

        /// <summary>
        /// Gets the unwrapped exception thrown by the command when <see cref="Status"/> is <see cref="CommandExecutionStatus.Exception"/>; otherwise <c>null</c>.
        /// </summary>
        public Exception Exception { get; }

        /// <summary>
        /// Gets whether <see cref="Status"/> equals <see cref="CommandExecutionStatus.Success"/>.
        /// </summary>
        public bool Succeeded => Status == CommandExecutionStatus.Success;

        /// <summary>
        /// Creates a new <see cref="CommandExecutionResult"/>.
        /// </summary>
        /// <param name="status">Execution outcome status.</param>
        /// <param name="commandId">Command identifier; <c>null</c> defaults to an empty string.</param>
        /// <param name="message">Optional diagnostic message; <c>null</c> defaults to an empty string.</param>
        /// <param name="exception">Optional exception raised during execution.</param>
        public CommandExecutionResult(CommandExecutionStatus status, string commandId, string message = null, Exception exception = null)
        {
            Status = status;
            CommandId = commandId ?? string.Empty;
            Message = message ?? string.Empty;
            Exception = exception;
        }
    }

    /// <summary>
    /// Pure-C# registry that stores debug commands, resolves suggestions, discovers providers/attributes, and dispatches input lines.
    /// In non-development release builds (without <c>DEVQA_ALLOW_COMMANDS_IN_RELEASE</c>), discovery and execution are safely inert
    /// while the public API remains fully compilable.
    /// </summary>
    public sealed class DebugCommandRegistry
    {
        private readonly Dictionary<string, DebugCommandBase> _commandsById =
            new Dictionary<string, DebugCommandBase>(StringComparer.OrdinalIgnoreCase);

        private readonly List<DebugCommandBase> _orderedCommands = new List<DebugCommandBase>();

        /// <summary>
        /// Gets the number of registered commands.
        /// </summary>
        public int Count => _orderedCommands.Count;

        /// <summary>
        /// Gets all registered commands in registration order.
        /// </summary>
        public IReadOnlyList<DebugCommandBase> Commands => _orderedCommands;

        /// <summary>
        /// Registers a command by its case-insensitive <see cref="DebugCommandBase.commandId"/>.
        /// </summary>
        /// <param name="command">Non-null command definition to add.</param>
        /// <param name="overwriteExisting">When <c>true</c>, replaces an existing command with the same ID in-place; when <c>false</c>, preserves the existing registration.</param>
        /// <returns><c>true</c> if the command was added or replaced; <c>false</c> if an existing entry was kept or commands are stripped in release builds.</returns>
        public bool Register(DebugCommandBase command, bool overwriteExisting = true)
        {
            if (command == null)
            {
                throw new ArgumentNullException(nameof(command));
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
            if (_commandsById.TryGetValue(command.commandId, out var existing))
            {
                if (!overwriteExisting)
                {
                    return false;
                }

                var index = _orderedCommands.IndexOf(existing);
                if (index >= 0)
                {
                    _orderedCommands[index] = command;
                }
                else
                {
                    _orderedCommands.Add(command);
                }

                _commandsById[command.commandId] = command;
                return true;
            }

            _commandsById[command.commandId] = command;
            _orderedCommands.Add(command);
            return true;
#else
            return false;
#endif
        }

        /// <summary>
        /// Removes the command matching <paramref name="commandId"/> (case-insensitive).
        /// </summary>
        /// <param name="commandId">Identifier of the command to remove.</param>
        /// <returns><c>true</c> if a matching command was found and removed; otherwise <c>false</c>.</returns>
        public bool Unregister(string commandId)
        {
            if (string.IsNullOrWhiteSpace(commandId))
            {
                return false;
            }

            if (!_commandsById.TryGetValue(commandId, out var existing))
            {
                return false;
            }

            _commandsById.Remove(commandId);
            _orderedCommands.Remove(existing);
            return true;
        }

        /// <summary>
        /// Looks up a registered command by its case-insensitive identifier.
        /// </summary>
        /// <param name="commandId">Identifier to search for.</param>
        /// <param name="command">Matched command when found; otherwise <c>null</c>.</param>
        /// <returns><c>true</c> if a command with <paramref name="commandId"/> is registered; otherwise <c>false</c>.</returns>
        public bool TryGetCommand(string commandId, out DebugCommandBase command)
        {
            if (string.IsNullOrWhiteSpace(commandId))
            {
                command = null;
                return false;
            }

            return _commandsById.TryGetValue(commandId, out command);
        }

        /// <summary>
        /// Checks whether a command with the given case-insensitive identifier is registered.
        /// </summary>
        /// <param name="commandId">Identifier to check.</param>
        /// <returns><c>true</c> if registered; otherwise <c>false</c>.</returns>
        public bool Contains(string commandId) => TryGetCommand(commandId, out _);

        /// <summary>
        /// Removes all registered commands from this registry.
        /// </summary>
        public void Clear()
        {
            _commandsById.Clear();
            _orderedCommands.Clear();
        }

        /// <summary>
        /// Returns matching command IDs for autocomplete, ordering prefix matches alphabetically before substring matches.
        /// Returns an empty list once the input contains a space (entering argument mode).
        /// </summary>
        /// <param name="input">Current console input text.</param>
        /// <returns>List of suggested command identifiers.</returns>
        public List<string> GetSuggestions(string input)
        {
            var results = new List<string>();
            if (string.IsNullOrWhiteSpace(input))
            {
                return results;
            }

            var trimmed = input.TrimStart();
            var spaceIndex = trimmed.IndexOf(' ');
            if (spaceIndex >= 0)
            {
                return results;
            }

            var prefixMatches = new List<string>();
            var containsMatches = new List<string>();

            foreach (var command in _orderedCommands)
            {
                if (command == null) continue;

                if (command.commandId.StartsWith(trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    prefixMatches.Add(command.commandId);
                }
                else if (command.commandId.IndexOf(trimmed, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    containsMatches.Add(command.commandId);
                }
            }

            prefixMatches.Sort(StringComparer.OrdinalIgnoreCase);
            containsMatches.Sort(StringComparer.OrdinalIgnoreCase);

            results.AddRange(prefixMatches);
            results.AddRange(containsMatches);
            return results;
        }

        /// <summary>
        /// Tokenizes and executes a full console command line, catching invocation exceptions into a structured result.
        /// </summary>
        /// <param name="inputLine">Raw command line containing the command ID and optional arguments.</param>
        /// <returns>Structured <see cref="CommandExecutionResult"/> describing success, validation failure, or exception details.</returns>
        public CommandExecutionResult Execute(string inputLine)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
            var tokens = CommandTokenizer.Tokenize(inputLine);
            if (tokens.Length == 0)
            {
                return new CommandExecutionResult(CommandExecutionStatus.EmptyInput, string.Empty);
            }

            var commandId = tokens[0];
            if (!_commandsById.TryGetValue(commandId, out var command) || command == null)
            {
                return new CommandExecutionResult(
                    CommandExecutionStatus.UnknownCommand,
                    commandId,
                    $"Unknown command: '{commandId}'. Type 'help' to see available commands.");
            }

            var args = tokens.Length > 1 ? tokens[1..] : Array.Empty<string>();
            try
            {
                if (command.TryExecute(args, out var error))
                {
                    return new CommandExecutionResult(CommandExecutionStatus.Success, command.commandId);
                }

                return new CommandExecutionResult(
                    CommandExecutionStatus.InvalidArguments,
                    command.commandId,
                    error);
            }
            catch (TargetInvocationException tie) when (tie.InnerException != null)
            {
                return new CommandExecutionResult(
                    CommandExecutionStatus.Exception,
                    command.commandId,
                    $"Failed to execute command '{command.commandId}': {tie.InnerException.Message}",
                    tie.InnerException);
            }
            catch (Exception ex)
            {
                return new CommandExecutionResult(
                    CommandExecutionStatus.Exception,
                    command.commandId,
                    $"Failed to execute command '{command.commandId}': {ex.Message}",
                    ex);
            }
#else
            return new CommandExecutionResult(
                CommandExecutionStatus.DisabledInReleaseBuild,
                string.Empty,
                "Debug commands are disabled in release builds.");
#endif
        }

        /// <summary>
        /// Scans non-system assemblies for concrete <see cref="IDebugCommandProvider"/> implementations and static methods marked with <see cref="DebugCommandAttribute"/>.
        /// </summary>
        /// <param name="assemblies">Assemblies to inspect; system, Unity engine/editor, and NUnit assemblies are skipped automatically.</param>
        /// <param name="onWarning">Optional callback invoked when a provider fails to instantiate or a method fails to register.</param>
        /// <returns>Total number of commands registered across all scanned assemblies.</returns>
        public int DiscoverFromAssemblies(IEnumerable<Assembly> assemblies, Action<string> onWarning = null)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
            if (assemblies == null)
            {
                return 0;
            }

            var registeredCount = 0;

            foreach (var assembly in assemblies)
            {
                if (assembly == null || IsSystemAssembly(assembly))
                {
                    continue;
                }

                Type[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException ex)
                {
                    types = ex.Types;
                }

                if (types == null) continue;

                foreach (var type in types)
                {
                    if (type == null) continue;

                    if (!type.IsInterface && !type.IsAbstract && typeof(IDebugCommandProvider).IsAssignableFrom(type))
                    {
                        try
                        {
                            if (Activator.CreateInstance(type) is IDebugCommandProvider provider)
                            {
                                var command = provider.GetCommand();
                                if (command != null && Register(command))
                                {
                                    registeredCount++;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            onWarning?.Invoke($"Failed to register command provider '{type.FullName}': {ex.Message}");
                        }
                    }

                    registeredCount += RegisterAttributedMethods(type, targetInstance: null, onWarning);
                }
            }

            return registeredCount;
#else
            return 0;
#endif
        }

        /// <summary>
        /// Registers methods declared directly on <paramref name="type"/> that are decorated with <see cref="DebugCommandAttribute"/>.
        /// Scans static methods when <paramref name="targetInstance"/> is <c>null</c>, or instance methods bound to <paramref name="targetInstance"/> otherwise.
        /// </summary>
        /// <param name="type">Type declaring the attributed methods.</param>
        /// <param name="targetInstance">Target object for instance methods, or <c>null</c> to scan static methods.</param>
        /// <param name="onWarning">Optional callback invoked if wrapping or registering a method throws.</param>
        /// <returns>Number of commands registered from <paramref name="type"/>.</returns>
        public int RegisterAttributedMethods(Type type, object targetInstance = null, Action<string> onWarning = null)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
            if (type == null)
            {
                return 0;
            }

            var bindingFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            bindingFlags |= targetInstance == null ? BindingFlags.Static : BindingFlags.Instance;

            var registered = 0;
            foreach (var method in type.GetMethods(bindingFlags))
            {
                var attribute = method.GetCustomAttribute<DebugCommandAttribute>();
                if (attribute == null) continue;

                try
                {
                    var command = new ReflectedMethodCommand(attribute, method, targetInstance);
                    if (Register(command))
                    {
                        registered++;
                    }
                }
                catch (Exception ex)
                {
                    onWarning?.Invoke($"Failed to register [DebugCommand] method '{type.FullName}.{method.Name}': {ex.Message}");
                }
            }

            return registered;
#else
            return 0;
#endif
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD || DEVQA_ALLOW_COMMANDS_IN_RELEASE
        /// <summary>
        /// Filters out CLR, Unity runtime/editor, and NUnit assemblies during reflection discovery to reduce startup overhead.
        /// </summary>
        private static bool IsSystemAssembly(Assembly assembly)
        {
            var name = assembly.GetName().Name;
            if (string.IsNullOrEmpty(name)) return true;

            return name.StartsWith("System", StringComparison.Ordinal) ||
                   name.StartsWith("mscorlib", StringComparison.Ordinal) ||
                   name.StartsWith("netstandard", StringComparison.Ordinal) ||
                   name.StartsWith("Microsoft.", StringComparison.Ordinal) ||
                   name.StartsWith("Mono.", StringComparison.Ordinal) ||
                   name.StartsWith("UnityEngine", StringComparison.Ordinal) ||
                   name.StartsWith("UnityEditor", StringComparison.Ordinal) ||
                   name.StartsWith("Unity.", StringComparison.Ordinal) ||
                   name.StartsWith("nunit.", StringComparison.Ordinal);
        }

        /// <summary>
        /// Internal command adapter wrapping a reflected method annotated with <see cref="DebugCommandAttribute"/>.
        /// </summary>
        private sealed class ReflectedMethodCommand : DebugCommandBase
        {
            private readonly MethodInfo _method;
            private readonly object _target;
            private readonly ParameterInfo[] _parameters;

            public ReflectedMethodCommand(DebugCommandAttribute attribute, MethodInfo method, object target)
                : base(attribute.CommandId, attribute.Description, BuildDefaultFormat(attribute, method))
            {
                _method = method;
                _target = target;
                _parameters = method.GetParameters();
            }

            private static string BuildDefaultFormat(DebugCommandAttribute attribute, MethodInfo method)
            {
                if (!string.Equals(attribute.Format, attribute.CommandId, StringComparison.Ordinal))
                {
                    return attribute.Format;
                }

                var parameters = method.GetParameters();
                if (parameters.Length == 0)
                {
                    return attribute.CommandId;
                }

                var formattedParams = parameters.Select(p =>
                    p.HasDefaultValue ? $"[{p.Name}]" : $"<{p.Name}>");
                return $"{attribute.CommandId} {string.Join(" ", formattedParams)}";
            }

            public override bool TryExecute(string[] args, out string error)
            {
                args ??= Array.Empty<string>();

                if (_parameters.Length == 0)
                {
                    _method.Invoke(_target, null);
                    error = null;
                    return true;
                }

                if (_parameters.Length == 1 && _parameters[0].ParameterType == typeof(string[]))
                {
                    _method.Invoke(_target, new object[] { args });
                    error = null;
                    return true;
                }

                var invokeArgs = new object[_parameters.Length];
                for (var i = 0; i < _parameters.Length; i++)
                {
                    var param = _parameters[i];
                    if (i >= args.Length)
                    {
                        if (param.HasDefaultValue)
                        {
                            invokeArgs[i] = param.DefaultValue;
                            continue;
                        }

                        error = $"Missing argument '{param.Name}'. Usage: {commandFormat}";
                        return false;
                    }

                    if (!CommandArgumentParser.TryConvert(args[i], param.ParameterType, out var converted, out var parseError))
                    {
                        error = $"Argument '{param.Name}' error: {parseError} Usage: {commandFormat}";
                        return false;
                    }

                    invokeArgs[i] = converted;
                }

                _method.Invoke(_target, invokeArgs);
                error = null;
                return true;
            }
        }
#endif
    }
}
