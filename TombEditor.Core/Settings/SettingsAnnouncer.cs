using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using TombEditor.Lighting;
using TombEditor.Sessions;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;
using TombLib.Workbench.Threading;

namespace TombEditor.Settings;

/// <summary>
/// Announces applied settings (<see cref="ISettingsAnnouncer"/>) to the level session that is open, if there is one, and to the views.
/// </summary>
/// <param name="sessions">The level sessions, whose current one hears the settings first and whose lighting follows them last.</param>
/// <param name="messenger">The messenger of the program, on which the settings are announced.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, on which the settings are announced; without one, they are announced on the thread that announces them.</param>
public sealed class SettingsAnnouncer(ILevelSessionHost sessions, IMessenger messenger, IUiDispatcher? dispatcher = null) : ISettingsAnnouncer
{
    /// <inheritdoc/>
    public void AnnounceApplied(bool updateKeyboardShortcuts = false, bool updateLayout = false, bool updateToolbarLayout = false)
        => dispatcher.RunOnUiThread(() => AnnounceToEverybody(new SettingsAppliedMessage(updateKeyboardShortcuts, updateLayout, updateToolbarLayout)));

    /// <inheritdoc/>
    public void AnnounceStepHeight(int previous, int current)
        => dispatcher.RunOnUiThread(() => messenger.Send(new StepHeightChangedMessage(previous, current)));

    /// <inheritdoc/>
    public void AnnounceObjectBrush()
        => dispatcher.RunOnUiThread(() => messenger.Send(new ObjectBrushSettingsChangedMessage()));

    private void AnnounceToEverybody(SettingsAppliedMessage message)
    {
        messenger.SendThroughSession(message, sessions.Current);

        // The rooms are lit after the views took over the settings that they draw the light with.
        sessions.Current?.Services.GetRequiredService<ILevelLighting>().FollowPreviewQuality();
    }
}
