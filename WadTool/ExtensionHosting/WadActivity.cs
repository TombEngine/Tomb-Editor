#nullable enable

using TombLib.Extensions.Hosting;
using TombLib.WPF.Services.Abstract;
using WadTool.Documents;
using WadTool.History;
using WadTool.Sessions;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Keeps the commands that extensions run out of the destination wad while an editor of one of its objects is open or a change of it goes on.
/// </summary>
/// <param name="workspace">The open wads.</param>
/// <param name="text">The texts of WadTool.</param>
internal sealed class WadActivity(IWadWorkspace workspace, ILocalizationService text) : IProgramActivity
{
    /// <inheritdoc />
    public string? GetBusyReason()
    {
        if (workspace.Destination is not { } destination)
            return null;

        if (WadHistory.Of(destination).IsRecording)
            return text["~WadToolCommands.ExtensionEditRunning"];

        return WadEditorSessions.Of(destination).Sessions.Count > 0 ? text["~WadToolCommands.ExtensionEditWindowOpen"] : null;
    }
}
