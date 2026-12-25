using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using TombEditor.Lighting;
using TombEditor.Sessions;

namespace TombEditor.Settings;

/// <summary>
/// Announces applied settings (<see cref="ISettingsAnnouncer"/>) to the level session that is open, if there is one, and to the views.
/// </summary>
/// <param name="sessions">The level sessions, whose current one hears the settings first and whose lighting follows them last.</param>
/// <param name="messenger">The messenger of the editor, on which the settings are announced.</param>
public sealed class SettingsAnnouncer(ILevelSessionHost sessions, IMessenger messenger) : ISettingsAnnouncer
{
    /// <inheritdoc/>
    public void AnnounceApplied(bool updateKeyboardShortcuts = false, bool updateLayout = false, bool updateToolbarLayout = false)
    {
        messenger.SendThroughSession(new SettingsAppliedMessage(updateKeyboardShortcuts, updateLayout, updateToolbarLayout), sessions.Current);

        // The rooms are lit after the views took over the settings that they draw the light with.
        sessions.Current?.Services.GetRequiredService<ILevelLighting>().FollowPreviewQuality();
    }
}
