using TombEditor.Extensions;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// A command of an extension with its id in the editor.
/// </summary>
/// <param name="Id">The id of the command in the editor.</param>
/// <param name="Extension">The extension.</param>
/// <param name="Command">The command.</param>
public sealed record ExtensionCommandEntry(string Id, RunningExtension Extension, ExtensionCommand Command);
