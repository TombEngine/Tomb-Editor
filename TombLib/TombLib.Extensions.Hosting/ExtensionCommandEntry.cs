
namespace TombLib.Extensions.Hosting;

/// <summary>
/// A command of an extension with its id in the program.
/// </summary>
/// <param name="Id">The id of the command in the program.</param>
/// <param name="Extension">The extension.</param>
/// <param name="Command">The command.</param>
public sealed record ExtensionCommandEntry(string Id, RunningExtension Extension, ExtensionCommand Command);
