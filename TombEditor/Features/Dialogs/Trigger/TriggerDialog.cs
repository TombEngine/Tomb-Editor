#nullable enable

using TombEditor.Commands.Objects;
using TombEditor.Composition;
using TombEditor.Navigation;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Triggers;
using TombLib;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Workbench.Settings;

namespace TombEditor.Features.Dialogs.Trigger;

/// <summary>Opens the trigger window for new and for placed triggers.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="settings">The settings of the user.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="navigation">Shows the objects and the rooms that a trigger names.</param>
/// <param name="placing">Puts new triggers on sectors.</param>
/// <param name="editing">Edits an object in its window.</param>
/// <param name="windows">Makes and shows the window.</param>
internal sealed class TriggerDialog(
    LevelSession session,
    ISettings settings,
    ISelectionService selection,
    RoomNavigation navigation,
    TriggerPlacing placing,
    ObjectWindowEditing editing,
    LevelWindows windows)
{
    /// <summary>
    /// Lets the user edit a new trigger for an object, and puts it on sectors of the selected room after OK, with one more for each other moveable of a group.
    /// </summary>
    /// <param name="area">The sectors of the room.</param>
    /// <param name="target">The object, or <see langword="null"/> for none.</param>
    /// <param name="owner">The window that owns the dialog.</param>
    /// <returns><see langword="false"/> when the user cancelled.</returns>
    public bool Add(RectangleInt2 area, ObjectInstance? target, IWindowOwner? owner)
    {
        // The room that is selected now, whatever a link of the window shows.
        Room room = selection.Room;
        NewTriggers triggers = NewTriggers.For(session.Level.Settings, area, target, settings.Get(InterfaceSettings.AutoFillTriggerTypesForSwitchAndKey));
        TriggerWindowViewModel viewModel = CreateViewModel(triggers.First);

        windows.Show(viewModel, owner);

        if (viewModel.DialogResult != true)
            return false;

        placing.Place(room, area, triggers.Complete());

        return true;
    }

    /// <summary>Lets the user edit a trigger of the level.</summary>
    /// <param name="trigger">The trigger.</param>
    /// <param name="owner">The window that owns the dialog.</param>
    /// <returns><see langword="false"/> when the user cancelled.</returns>
    public bool Edit(TriggerInstance trigger, IWindowOwner? owner)
        => editing.Edit(trigger, CreateViewModel(trigger), owner);

    // The links of the window to objects and rooms show them in the editor.
    private TriggerWindowViewModel CreateViewModel(TriggerInstance trigger)
    {
        TriggerWindowViewModel viewModel = windows.Create<TriggerWindowViewModel>(trigger, session.Level);

        viewModel.SelectObject = navigation.ShowObject;
        viewModel.SelectRoom = navigation.SelectRoom;

        return viewModel;
    }
}
