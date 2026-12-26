using TombEditor.AutoSave;
using TombEditor.Documents;
using TombEditor.Events;
using TombEditor.Lighting;
using TombEditor.Modes;
using TombEditor.Notifications;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Settings;
using TombEditor.Shell;
using TombEditor.Statistics;
using TombEditor.Undo;
using TombEditor.Viewport;

namespace TombEditor.Tests.Infrastructure;

/// <summary>Hears every message that the views of the program can hear, on their thread and in the place that a view has which registers at the same time (<see cref="Workspace.Hear"/>).</summary>
internal sealed class MessageListener : IDisposable
{
    private static readonly Action<ViewMessages.Registration<MessageListener>>[] s_types =
    [
        // The level and its files.
        static messages => messages.On<LevelOpenedMessage>(Hear),
        static messages => messages.On<LevelFileNameChangedMessage>(Hear),
        static messages => messages.On<UnsavedChangesChangedMessage>(Hear),
        static messages => messages.On<LevelSettingsReplacedMessage>(Hear),
        static messages => messages.On<AutoSaveCompletedMessage>(Hear),
        static messages => messages.On<LevelCompiledMessage>(Hear),

        // The changes of the level.
        static messages => messages.On<RoomGeometryChangedMessage>(Hear),
        static messages => messages.On<RoomTextureChangedMessage>(Hear),
        static messages => messages.On<RoomPositionChangedMessage>(Hear),
        static messages => messages.On<RoomPropertiesChangedMessage>(Hear),
        static messages => messages.On<RoomSectorPropertiesChangedMessage>(Hear),
        static messages => messages.On<RoomListChangedMessage>(Hear),
        static messages => messages.On<ObjectChangedMessage>(Hear),
        static messages => messages.On<LoadedWadsChangedMessage>(Hear),
        static messages => messages.On<LoadedSoundCatalogsChangedMessage>(Hear),
        static messages => messages.On<LoadedTexturesChangedMessage>(Hear),
        static messages => messages.On<LoadedImportedGeometriesChangedMessage>(Hear),
        static messages => messages.On<LoadedScriptsChangedMessage>(Hear),
        static messages => messages.On<AnimatedTexturesChangedMessage>(Hear),
        static messages => messages.On<EventSetsChangedMessage>(Hear),
        static messages => messages.On<MergedStaticsChangedMessage>(Hear),
        static messages => messages.On<TextureSoundsChangedMessage>(Hear),
        static messages => messages.On<BumpmapsChangedMessage>(Hear),
        static messages => messages.On<GameVersionChangedMessage>(Hear),
        static messages => messages.On<PaletteRestoredMessage>(Hear),
        static messages => messages.On<UndoStackChangedMessage>(Hear),
        static messages => messages.On<RoomsRelitMessage>(Hear),
        static messages => messages.On<LevelStatisticsChangedMessage>(Hear),

        // The selection and the picks.
        static messages => messages.On<RoomSelectionChangedMessage>(Hear),
        static messages => messages.On<ObjectSelectionChangedMessage>(Hear),
        static messages => messages.On<SectorSelectionChangedMessage>(Hear),
        static messages => messages.On<SectorHighlightChangedMessage>(Hear),
        static messages => messages.On<SelectedTextureChangedMessage>(Hear),
        static messages => messages.On<ChosenItemsChangedMessage>(Hear),
        static messages => messages.On<BookmarkChangedMessage>(Hear),
        static messages => messages.On<LevelTextureShownMessage>(Hear),

        // The mode, the settings and the 3D view.
        static messages => messages.On<ModeChangedMessage>(Hear),
        static messages => messages.On<ToolChangedMessage>(Hear),
        static messages => messages.On<ActionChangedMessage>(Hear),
        static messages => messages.On<HighlightedSplitChangedMessage>(Hear),
        static messages => messages.On<SettingsAppliedMessage>(Hear),
        static messages => messages.On<StepHeightChangedMessage>(Hear),
        static messages => messages.On<ObjectBrushSettingsChangedMessage>(Hear),
        static messages => messages.On<SelectionHiddenChangedMessage>(Hear),
        static messages => messages.On<CameraResetMessage>(Hear),
        static messages => messages.On<CameraPreviewToggledMessage>(Hear),
        static messages => messages.On<FlyModeToggledMessage>(Hear),
        static messages => messages.On<SectorColoringChangedMessage>(Hear),

        // The main window.
        static messages => messages.On<ShellActivatedMessage>(Hear),
        static messages => messages.On<RenderingSuspendedMessage>(Hear),
        static messages => messages.On<RenderingResumedMessage>(Hear),
        static messages => messages.On<QuitRequestedMessage>(Hear),
        static messages => messages.On<ToolWindowToggleRequestedMessage>(Hear),
        static messages => messages.On<LayoutSwitchRequestedMessage>(Hear),
        static messages => messages.On<DefaultControlRequestedMessage>(Hear),
        static messages => messages.On<CommandPaletteRequestedMessage>(Hear),
        static messages => messages.On<PaletteResetRequestedMessage>(Hear),
        static messages => messages.On<NotificationPostedMessage>(Hear),
        static messages => messages.On<NotificationsClearedMessage>(Hear)
    ];

    private readonly ViewMessages _messages;
    private readonly Action<object> _handler;

    /// <summary>Starts to listen.</summary>
    /// <param name="messages">The messages to the views.</param>
    /// <param name="handler">Takes each message.</param>
    public MessageListener(ViewMessages messages, Action<object> handler)
    {
        (_messages, _handler) = (messages, handler);

        foreach (Action<ViewMessages.Registration<MessageListener>> register in s_types)
            register(messages.For(this));
    }

    /// <summary>Ends the listening.</summary>
    public void Dispose()
        => _messages.Stop(this);

    private static void Hear<TMessage>(MessageListener listener, TMessage message) where TMessage : class
        => listener._handler(message);
}
