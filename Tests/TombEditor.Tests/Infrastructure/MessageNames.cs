using TombEditor.AutoSave;
using TombEditor.Documents;
using TombEditor.Lighting;
using TombEditor.Notifications;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Settings;
using TombEditor.Shell;
using TombEditor.Statistics;
using TombEditor.Viewport;
using TombLib.LevelData;

namespace TombEditor.Tests.Infrastructure;

/// <summary>The names by which the recorded files call the messages.</summary>
internal static class MessageNames
{
    // The messages whose name in the files is another one than their own.
    private static readonly Dictionary<Type, string> s_names = new()
    {
        [typeof(LevelOpenedMessage)] = "LevelChangedEvent",
        [typeof(UnsavedChangesChangedMessage)] = "HasUnsavedChangesChangedEvent",
        [typeof(AutoSaveCompletedMessage)] = "AutosaveEvent",
        [typeof(LevelCompiledMessage)] = "LevelCompilationCompletedEvent",
        [typeof(LoadedSoundCatalogsChangedMessage)] = "LoadedSoundsCatalogsChangedEvent",
        [typeof(PaletteRestoredMessage)] = "PaletteChangedEvent",
        [typeof(RoomsRelitMessage)] = "RoomLightingChangedEvent",
        [typeof(LevelStatisticsChangedMessage)] = "StatisticsChangedEvent",
        [typeof(ObjectSelectionChangedMessage)] = "SelectedObjectChangedEvent",
        [typeof(SectorSelectionChangedMessage)] = "SelectedSectorsChangedEvent",
        [typeof(SectorHighlightChangedMessage)] = "HighlightedSectorChangedEvent",
        [typeof(SelectedTextureChangedMessage)] = "SelectedTexturesChangedEvent",
        [typeof(BookmarkChangedMessage)] = "BookmarkedObjectChanged",
        [typeof(LevelTextureShownMessage)] = "SelectedLevelTextureChangedSetEvent",
        [typeof(SettingsAppliedMessage)] = "ConfigurationChangedEvent",
        [typeof(SelectionHiddenChangedMessage)] = "HideSelectionEvent",
        [typeof(CameraResetMessage)] = "ResetCameraEvent",
        [typeof(CameraPreviewToggledMessage)] = "ToggleCameraPreviewEvent",
        [typeof(FlyModeToggledMessage)] = "ToggleFlyModeEvent",
        [typeof(SectorColoringChangedMessage)] = "ChangeSectorColoringInfoEvent",
        [typeof(ShellActivatedMessage)] = "EditorFocusedEvent",
        [typeof(RenderingSuspendedMessage)] = "SuspendRenderingEvent",
        [typeof(RenderingResumedMessage)] = "ResumeRenderingEvent",
        [typeof(QuitRequestedMessage)] = "EditorQuitEvent",
        [typeof(ToolWindowToggleRequestedMessage)] = "ToolWindowToggleEvent",
        [typeof(LayoutSwitchRequestedMessage)] = "SwitchLayoutEvent",
        [typeof(DefaultControlRequestedMessage)] = "DefaultControlActivationEvent",
        [typeof(PaletteResetRequestedMessage)] = "ResetPaletteEvent",
        [typeof(NotificationPostedMessage)] = "MessageEvent",
        [typeof(NotificationsClearedMessage)] = "MessageEvent"
    };

    /// <summary>Gives the name of a message in the recorded files.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The name, such as <c>RoomGeometryChangedEvent</c>.</returns>
    public static string Of(object message)
    {
        if (message is RoomSelectionChangedMessage rooms)
            return rooms.IsOtherRoom ? "SelectedRoomChangedEvent" : "SelectedRoomsChangedEvent";

        Type type = message.GetType();

        return s_names.GetValueOrDefault(type) ?? type.Name[..^"Message".Length] + "Event";
    }

    /// <summary>Gives the messages as the recorded files count them: rooms whose lighting was computed together are one entry for each room.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The message, or one message for each room.</returns>
    public static IEnumerable<object> Split(object message)
        => message is RoomsRelitMessage relit ? relit.Rooms.Select(static room => new RoomsRelitMessage([room])) : [message];

    /// <summary>Gives the room that a message is about.</summary>
    /// <param name="message">The message, one of <see cref="Split"/>.</param>
    /// <returns>The room, or <see langword="null"/> for a message about something else.</returns>
    public static Room? RoomOf(object message)
        => message switch
        {
            RoomGeometryChangedMessage change => change.Room,
            RoomTextureChangedMessage change => change.Room,
            RoomPositionChangedMessage change => change.Room,
            RoomPropertiesChangedMessage change => change.Room,
            RoomSectorPropertiesChangedMessage change => change.Room,
            RoomsRelitMessage relit => relit.Rooms[0],
            _ => null
        };
}
