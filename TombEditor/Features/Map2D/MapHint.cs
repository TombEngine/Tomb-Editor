#nullable enable

using TombEditor.Notifications;
using TombEditor.Settings;
using TombLib.Utils;
using TombLib.Workbench.Settings;

namespace TombEditor.Features.Map2D;

/// <summary>Tells a new user how the 2D map is used.</summary>
/// <param name="settings">Keeps how often the hint was shown.</param>
/// <param name="notifications">Shows the hint.</param>
/// <param name="announcer">Announces the changed settings.</param>
internal sealed class MapHint(ISettings settings, INotificationService notifications, ISettingsAnnouncer announcer)
{
    // More than once, so that the user is likely to notice.
    private const int MaxShownCount = 3;

    /// <summary>Shows the hint, unless the user has seen it often enough.</summary>
    public void Show()
    {
        int shownCount = settings.Get(UiStateSettings.Map2DHintShownCount);

        if (shownCount >= MaxShownCount)
            return;

        notifications.NotifyOrClear(
            "Double click or Alt + click on the map to add or remove depth probe.\n"
            + "Click and drag on the emptiness to start selection by area or use the middle mouse button.\n"
            + "Selection can be changed using Ctrl or Shift. To copy rooms, press Ctrl while moving.",
            PopupType.Info);

        _ = settings.SetAsync(UiStateSettings.Map2DHintShownCount, shownCount + 1);
        announcer.AnnounceApplied();
    }
}
