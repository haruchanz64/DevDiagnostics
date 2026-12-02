namespace Haru.Diagnostics.Commands
{
    /// <summary>
    /// Supplies a <see cref="DebugCommandBase"/> definition for automatic reflection discovery.
    /// Implementing types must be non-abstract and expose a parameterless constructor.
    /// </summary>
    public interface IDebugCommandProvider
    {
        /// <summary>
        /// Creates and returns the command instance to register, or <c>null</c> to skip registration.
        /// </summary>
        /// <returns>The configured command instance, or <c>null</c>.</returns>
        DebugCommandBase GetCommand();
    }
}
