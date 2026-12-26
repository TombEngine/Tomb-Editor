#nullable enable

using System.Diagnostics.CodeAnalysis;
using Keys = TombLib.Input.EditorKey;
using TombEditor.Sessions;
using TombLib.Services;

namespace TombEditor.Commands;

public class CommandArgs
{
    /// <summary>The session of the level that the command runs on.</summary>
    public required LevelSession Session;

    /// <summary>The window that owns the dialogs of the command, or <see langword="null"/> for none.</summary>
    public IWindowOwner? Window;

    public Keys KeyData = Keys.None;

    public CommandArgs() { }

    [SetsRequiredMembers]
    public CommandArgs(IWindowOwner? window, LevelSession session)
    {
        Window = window;
        Session = session;
    }
}
