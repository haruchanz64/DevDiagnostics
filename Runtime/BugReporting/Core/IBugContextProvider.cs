using System.Collections.Generic;

namespace Haru.Diagnostics.BugReporting
{
    /// <summary>
    /// Extension contract for attaching game-specific key-value diagnostics (such as player health,
    /// inventory, level seed, or quest state) to every captured bug report via <see cref="BugReporter.RegisterContextProvider"/>.
    /// </summary>
    public interface IBugContextProvider
    {
        /// <summary>
        /// Gets the section heading used to group this provider's entries in exported reports and the Editor workbench.
        /// Falls back to the implementing type's name when null or whitespace.
        /// </summary>
        string SectionName { get; }

        /// <summary>
        /// Writes diagnostic key-value pairs into <paramref name="target"/> when a bug report is captured.
        /// </summary>
        /// <param name="target">Mutable dictionary populated by this provider for a single report snapshot.</param>
        void PopulateContext(IDictionary<string, string> target);
    }
}
