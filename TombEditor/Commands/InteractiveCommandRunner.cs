#nullable enable

using System;
using TombEditor.Composition;
using TombLib.Services;
using TombLib.WPF;

namespace TombEditor.Commands;

/// <summary>
/// Runs an interactive command as the main menu does: with the editor, and with the window that owns the dialogs of the moment. The key is not given: a command reads the modifier keys live.
/// The command groups (<see cref="CommandGroupContributor"/>) and the undo contributor (<see cref="TombEditorUndoContributor"/>) run the commands that they claim with it.
/// </summary>
/// <param name="editor">Gives the editor, which is read when a command runs.</param>
/// <param name="getWindowOwner">Returns the window that owns the dialogs, or <see langword="null"/> for the window of the moment (<see cref="WPFUtils.GetWindowOwner"/>), which is what the main menu passes; a test gives its own.</param>
public sealed class InteractiveCommandRunner(EditorAccessor editor, Func<IWindowOwner?>? getWindowOwner = null)
{
    private readonly Func<IWindowOwner?> _getWindowOwner = getWindowOwner ?? (static () => WPFUtils.GetWindowOwner());

    /// <summary>Runs a command.</summary>
    /// <param name="command">The interactive command.</param>
    public void Run(CommandObj command)
    {
        command.Execute?.Invoke(new CommandArgs
        {
            Editor = editor.Current,
            Window = _getWindowOwner()
        });
    }
}
