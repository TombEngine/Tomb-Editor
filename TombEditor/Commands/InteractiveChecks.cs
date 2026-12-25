#nullable enable

using TombEditor.Notifications;
using TombEditor.Selection;
using TombLib.Utils;

namespace TombEditor.Commands;

/// <summary>The checks that an interactive command makes before it runs. A check that fails tells the user why.</summary>
internal static class InteractiveChecks
{
    /// <summary>Checks that sectors of a room are selected.</summary>
    /// <param name="selection">The selection of the user.</param>
    /// <param name="notifications">Shows the message.</param>
    /// <returns><see langword="true"/> when they are; otherwise the user was asked to select some.</returns>
    public static bool AreSectorsSelected(ISelectionService selection, INotificationService notifications)
    {
        if (selection.Room is not null && selection.Sectors.Valid)
            return true;

        notifications.NotifyOrClear("Please select a valid group of sectors.", PopupType.Error);
        return false;
    }

    /// <summary>Checks that sectors of the current room are selected.</summary>
    /// <param name="editor">The editor whose selection is read.</param>
    /// <returns><see langword="true"/> when they are; otherwise the user was asked to select some.</returns>
    public static bool AreSectorsSelected(Editor editor)
        => AreSectorsSelected(editor.Service<ISelectionService>(), editor.Service<INotificationService>());

    /// <summary>Checks that the game version of the level has a feature.</summary>
    /// <param name="editor">The editor that shows the message.</param>
    /// <param name="isSupported">Whether the game has the feature.</param>
    /// <param name="feature">The name of the feature, as the start of the message.</param>
    /// <returns><paramref name="isSupported"/>.</returns>
    public static bool IsSupported(Editor editor, bool isSupported, string feature)
        => IsSupported(editor.Service<INotificationService>(), isSupported, feature);

    /// <summary>Checks that the game version of the level has a feature.</summary>
    /// <param name="notifications">Shows the message.</param>
    /// <param name="isSupported">Whether the game has the feature.</param>
    /// <param name="feature">The name of the feature, as the start of the message.</param>
    /// <returns><paramref name="isSupported"/>.</returns>
    public static bool IsSupported(INotificationService notifications, bool isSupported, string feature)
    {
        if (!isSupported)
            notifications.NotifyOrClear(feature + " is not supported in current game version.", PopupType.Info);

        return isSupported;
    }
}
