#nullable enable

using System.Diagnostics.CodeAnalysis;
using Keys = TombLib.Input.EditorKey;
using TombLib.Services;

namespace TombEditor.Commands;

public class CommandArgs
{
    public required Editor Editor;

    /// <summary>The window that owns the dialogs of the command, or <see langword="null"/> for none.</summary>
    public IWindowOwner? Window;

    public Keys KeyData = Keys.None;

    public CommandArgs() { }

    [SetsRequiredMembers]
    public CommandArgs(IWindowOwner? window, Editor editor)
    {
        Window = window;
        Editor = editor;
    }
}
