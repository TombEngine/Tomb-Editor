
namespace TombLib.Extensions.Hosting;

/// <summary>
/// A command of an extension with its id in the program.
/// </summary>
/// <param name="Id">The id of the command in the program.</param>
/// <param name="Extension">The extension.</param>
/// <param name="Command">The command.</param>
public sealed record ExtensionCommandEntry(string Id, RunningExtension Extension, ExtensionCommand Command)
{
    /// <summary>Gets a value indicating whether the program made the command to show and hide a panel of the extension (<see cref="IPanelCommands"/>).</summary>
    public bool IsPanel { get; init; }
}
