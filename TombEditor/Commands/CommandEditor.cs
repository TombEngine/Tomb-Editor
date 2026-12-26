#nullable enable

using TombEditor.Composition;

namespace TombEditor.Commands;

/// <summary>Gives a command the editor for what still takes it: the data of the clipboard and the dialogs of the level files.</summary>
internal static class CommandEditor
{
    /// <summary>Gets the editor that shows the level of a command.</summary>
    /// <param name="args">The arguments of the command.</param>
    /// <returns>The editor.</returns>
    public static Editor Of(CommandArgs args)
        => CommandServices.Get<EditorAccessor>(args).Current;
}
