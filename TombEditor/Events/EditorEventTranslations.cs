#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.AutoSave;
using TombEditor.Documents;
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
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Events;

/// <summary>
/// The messages of the services that the subscribers of the editor hear as events, with the event of each. A message that is missing here reaches only its own recipients.
/// </summary>
internal static class EditorEventTranslations
{
    /// <summary>Gets the translations, one for each type of message.</summary>
    public static IReadOnlyList<IEditorEventTranslation> All { get; } =
    [
        For<EditorEventMessage>(static message => message.Event),

        // The level and its files. The exception of a view that cannot show the level reaches the caller that opens it.
        new Translation<LevelOpenedMessage>(static message => [new Editor.LevelChangedEvent { Previous = message.PreviousLevel, Current = message.Session.Level }], handOverAtOnce: true),
        For<LevelFileNameChangedMessage>(static _ => new Editor.LevelFileNameChangedEvent()),
        For<UnsavedChangesChangedMessage>(static message => new Editor.HasUnsavedChangesChangedEvent { Previous = message.Previous, Current = message.Current }),
        For<LevelSettingsReplacedMessage>(static message => new Editor.LevelSettingsReplacedEvent { Previous = message.Previous, Current = message.Current }),
        For<AutoSaveCompletedMessage>(static message => new Editor.AutosaveEvent { Exception = message.Error, FileName = message.FileName, Time = message.Time }),
        For<LevelCompiledMessage>(static _ => new Editor.LevelCompilationCompletedEvent()),

        // The changes of the level.
        For<RoomGeometryChangedMessage>(static message => new Editor.RoomGeometryChangedEvent { Room = message.Room }),
        For<RoomTextureChangedMessage>(static message => new Editor.RoomTextureChangedEvent { Room = message.Room }),
        For<RoomPositionChangedMessage>(static message => new Editor.RoomPositionChangedEvent { Room = message.Room }),
        For<RoomPropertiesChangedMessage>(static message => new Editor.RoomPropertiesChangedEvent { Room = message.Room }),
        For<RoomSectorPropertiesChangedMessage>(static message => new Editor.RoomSectorPropertiesChangedEvent { Room = message.Room }),
        For<RoomListChangedMessage>(static _ => new Editor.RoomListChangedEvent()),
        For<ObjectChangedMessage>(static message => new Editor.ObjectChangedEvent { Room = message.Room, Object = message.Object, ChangeType = message.ChangeType }),
        For<LoadedWadsChangedMessage>(static _ => new Editor.LoadedWadsChangedEvent()),
        For<LoadedSoundCatalogsChangedMessage>(static _ => new Editor.LoadedSoundsCatalogsChangedEvent()),
        For<LoadedTexturesChangedMessage>(static message => new Editor.LoadedTexturesChangedEvent { NewToSelect = message.TextureToSelect }),
        For<LoadedImportedGeometriesChangedMessage>(static _ => new Editor.LoadedImportedGeometriesChangedEvent()),
        For<LoadedScriptsChangedMessage>(static _ => new Editor.LoadedScriptsChangedEvent()),
        For<AnimatedTexturesChangedMessage>(static _ => new Editor.AnimatedTexturesChangedEvent()),
        For<EventSetsChangedMessage>(static _ => new Editor.EventSetsChangedEvent()),
        For<MergedStaticsChangedMessage>(static _ => new Editor.MergedStaticsChangedEvent()),
        For<TextureSoundsChangedMessage>(static _ => new Editor.TextureSoundsChangedEvent()),
        For<BumpmapsChangedMessage>(static _ => new Editor.BumpmapsChangedEvent()),
        For<GameVersionChangedMessage>(static _ => new Editor.GameVersionChangedEvent()),
        For<PaletteRestoredMessage>(static _ => new Editor.PaletteChangedEvent()),
        For<UndoStackChangedMessage>(static message => new Editor.UndoStackChangedEvent
        {
            UndoPossible = message.UndoPossible,
            RedoPossible = message.RedoPossible,
            UndoReversible = message.UndoReversible,
            RedoReversible = message.RedoReversible
        }),
        new Translation<RoomsRelitMessage>(static message => [.. message.Rooms.Select(static room => new Editor.RoomLightingChangedEvent { Room = room })]),
        For<LevelStatisticsChangedMessage>(static _ => new Editor.StatisticsChangedEvent()),

        // The selection and the picks.
        For<RoomSelectionChangedMessage>(static message => CreateRoomEvent(message.Previous, message.Current)),
        For<ObjectSelectionChangedMessage>(static message => new Editor.SelectedObjectChangedEvent { Previous = message.Previous, Current = message.Current }),
        For<SectorSelectionChangedMessage>(static message => new Editor.SelectedSectorsChangedEvent { Previous = message.Previous, Current = message.Current }),
        For<SectorHighlightChangedMessage>(static message => new Editor.HighlightedSectorChangedEvent { Previous = message.Previous, Current = message.Current }),
        For<SelectedTextureChangedMessage>(static message => new Editor.SelectedTexturesChangedEvent { Previous = message.Previous, Current = message.Current }),
        For<ChosenItemsChangedMessage>(static message => new Editor.ChosenItemsChangedEvent { Previous = message.Previous, Current = message.Current }),
        For<BookmarkChangedMessage>(static message => new Editor.BookmarkedObjectChanged { Previous = message.Previous, Current = message.Current }),
        For<LevelTextureShownMessage>(static message => new Editor.SelectedLevelTextureChangedSetEvent { Texture = message.Texture }),

        // The mode, the settings and the 3D view.
        For<ModeChangedMessage>(static message => new Editor.ModeChangedEvent { Previous = message.Previous, Current = message.Current }),
        For<ToolChangedMessage>(static message => new Editor.ToolChangedEvent { Previous = message.Previous, Current = message.Current }),
        For<ActionChangedMessage>(static message => new Editor.ActionChangedEvent { Previous = message.Previous, Current = message.Current }),
        For<HighlightedSplitChangedMessage>(static message => new Editor.HighlightedSplitChangedEvent { Previous = message.Previous, Current = message.Current }),
        For<SettingsAppliedMessage>(static message => new Editor.ConfigurationChangedEvent
        {
            UpdateKeyboardShortcuts = message.UpdateKeyboardShortcuts,
            UpdateLayout = message.UpdateLayout,
            UpdateToolbarLayout = message.UpdateToolbarLayout
        }),
        For<StepHeightChangedMessage>(static message => new Editor.StepHeightChangedEvent { Previous = message.Previous, Current = message.Current }),
        For<ObjectBrushSettingsChangedMessage>(static _ => new Editor.ObjectBrushSettingsChangedEvent()),
        For<SelectionHiddenChangedMessage>(static message => new Editor.HideSelectionEvent { HideSelection = message.Current }),
        For<CameraResetMessage>(static message => new Editor.ResetCameraEvent { NewCamera = message.NewCamera, Room = message.Room }),
        For<CameraPreviewToggledMessage>(static message => new Editor.ToggleCameraPreviewEvent { PreviewState = message.On, Object = message.Camera }),
        For<FlyModeToggledMessage>(static message => new Editor.ToggleFlyModeEvent { FlyModeState = message.On }),
        For<SectorColoringChangedMessage>(static _ => new SectorColoringManager.ChangeSectorColoringInfoEvent()),

        // The main window.
        For<ShellActivatedMessage>(static _ => new Editor.EditorFocusedEvent()),
        For<RenderingSuspendedMessage>(static _ => new Editor.SuspendRenderingEvent()),
        For<RenderingResumedMessage>(static _ => new Editor.ResumeRenderingEvent()),
        For<QuitRequestedMessage>(static _ => new Editor.EditorQuitEvent()),
        For<ToolWindowToggleRequestedMessage>(static message => new Editor.ToolWindowToggleEvent { Name = message.Name }),
        For<LayoutSwitchRequestedMessage>(static message => new Editor.SwitchLayoutEvent { LayoutIndex = message.LayoutIndex }),
        For<DefaultControlRequestedMessage>(static message => new Editor.DefaultControlActivationEvent { ContainerName = message.ContainerName }),
        For<CommandPaletteRequestedMessage>(static _ => new Editor.CommandPaletteRequestedEvent()),
        For<PaletteResetRequestedMessage>(static _ => new Editor.ResetPaletteEvent()),
        For<NotificationPostedMessage>(static message => new Editor.MessageEvent { Message = message.Text, Type = message.Type, ForceInMainWindow = message.ShowWhileInactive }),
        For<NotificationsClearedMessage>(static _ => new Editor.MessageEvent { Message = string.Empty, Type = PopupType.None })
    ];

    private static Translation<TMessage> For<TMessage>(Func<TMessage, IEditorEvent> translate) where TMessage : class
        => new(message => [translate(message)]);

    // One event only: the one of the selected room when that is another one, otherwise the one of the list.
    private static IEditorEvent CreateRoomEvent(IReadOnlyList<Room>? previous, IReadOnlyList<Room> current)
    {
        IReadOnlyList<Room>? before = previous is { Count: > 0 } ? previous : null;

        if (before is null || before[0] != current[0])
            return new Editor.SelectedRoomChangedEvent(before, current);

        return new Editor.SelectedRoomsChangedEvent { Previous = before, Current = current };
    }

    private sealed class Translation<TMessage>(Func<TMessage, IEditorEvent[]> translate, bool handOverAtOnce = false) : IEditorEventTranslation where TMessage : class
    {
        // One delegate for all subscribers.
        private readonly MessageHandler<EditorEventSubscriptions.Subscriber, TMessage> _hear = (subscriber, message) => subscriber.Hear(message, translate, handOverAtOnce);

        /// <inheritdoc/>
        public void Register(IMessenger messenger, EditorEventSubscriptions.Subscriber subscriber)
            => messenger.Register(subscriber, _hear);
    }
}
