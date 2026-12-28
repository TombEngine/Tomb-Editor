using System.Collections.Generic;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Asks the user for the values of a command (<see cref="ExtensionCommand.Values"/>).
/// </summary>
public interface ICommandValuePrompt
{
    /// <summary>
    /// Asks the user, on the UI thread.
    /// </summary>
    /// <param name="entry">The command.</param>
    /// <returns>The values by their names, or <see langword="null"/> when the user cancelled.</returns>
    IReadOnlyDictionary<string, object>? Ask(ExtensionCommandEntry entry);
}
