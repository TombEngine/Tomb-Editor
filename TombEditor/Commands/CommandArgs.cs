#nullable enable

using System.Diagnostics.CodeAnalysis;
using TombEditor.Sessions;
using TombLib.Services;
using TombLib.Workbench.Commands;

namespace TombEditor.Commands;

public class CommandArgs
{
    /// <summary>The session of the level that the command runs on.</summary>
    public required LevelSession Session;

    /// <summary>The window that owns the dialogs of the command, or <see langword="null"/> for none.</summary>
    public IWindowOwner? Window;

    /// <summary>The values that the caller gives, which only an extension does.</summary>
    public InteractiveCommandValues Values = InteractiveCommandValues.None;

    /// <summary>
    /// How the command ended, which its body sets, or <see langword="null"/> when it does not say: then the command did its work unless a message refused it.
    /// </summary>
    public CommandEnd? End;

    public CommandArgs() { }

    [SetsRequiredMembers]
    public CommandArgs(IWindowOwner? window, LevelSession session)
    {
        Window = window;
        Session = session;
    }
}
