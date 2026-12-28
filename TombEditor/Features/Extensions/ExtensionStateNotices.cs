#nullable enable

using System.Linq;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.ExtensionHosting;
using TombEditor.Modes;
using TombEditor.Settings;
using TombLib.Extensions.Hosting;

namespace TombEditor.Features.Extensions;

/// <summary>
/// Has the toolbar ask for the state of the commands of the extensions again, when something changed that an extension can know of, or when an extension asks for it.
/// </summary>
/// <param name="commands">The commands of the extensions.</param>
/// <param name="requests">The wishes of the extensions.</param>
/// <param name="relay">Tells the surfaces to ask again.</param>
/// <param name="messages">Hands the messages to the class.</param>
internal sealed class ExtensionStateNotices(ExtensionCommands commands, CommandStateRequests requests, CommandStateRelay relay, ViewMessages messages)
{
    /// <summary>Starts to listen.</summary>
    public void Attach()
    {
        Detach();

        requests.Requested += Notify;
        messages.For(this)
            .On<LevelOpenedMessage>(static (notices, _) => notices.Notify())
            .On<UnsavedChangesChangedMessage>(static (notices, _) => notices.Notify())
            .On<SettingsAppliedMessage>(static (notices, _) => notices.Notify())
            .On<ToolChangedMessage>(static (notices, _) => notices.NotifyTools())
            .On<ModeChangedMessage>(static (notices, _) => notices.NotifyTools());
    }

    /// <summary>Stops to listen.</summary>
    public void Detach()
    {
        requests.Requested -= Notify;
        messages.Stop(this);
    }

    private void Notify()
        => relay.Notify(commands.All.Select(static entry => entry.Id));

    private void NotifyTools()
        => relay.Notify(commands.All.Where(static entry => LevelTools.IsTool(entry.Command)).Select(static entry => entry.Id));
}
