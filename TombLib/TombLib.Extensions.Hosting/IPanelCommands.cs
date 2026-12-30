using System.Collections.Generic;

namespace TombLib.Extensions.Hosting;

/// <summary>
/// Makes the commands that show and hide the panels of the extensions, in a program that has such panels.
/// </summary>
public interface IPanelCommands
{
    /// <summary>
    /// Gets the commands of an extension.
    /// </summary>
    /// <param name="extension">The extension, which runs.</param>
    /// <returns>One command for each panel. Its name has a dot, which no command that an extension adds itself can have.</returns>
    IEnumerable<ExtensionCommand> GetPanelCommands(RunningExtension extension);
}
