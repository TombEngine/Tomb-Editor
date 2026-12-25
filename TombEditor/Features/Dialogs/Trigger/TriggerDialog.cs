#nullable enable

using TombEditor.Settings;
using TombEditor.Triggers;
using TombLib;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.Trigger;

/// <summary>Opens the trigger window for new and for placed triggers.</summary>
internal static class TriggerDialog
{
    /// <summary>Lets the user edit a new trigger for an object, and puts it on the sectors after OK, with one more for each other moveable of a group.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="room">The room.</param>
    /// <param name="area">The sectors of the room.</param>
    /// <param name="target">The object, or <see langword="null"/> for none.</param>
    /// <param name="owner">The window that owns the dialog.</param>
    public static void Add(Editor editor, Room room, RectangleInt2 area, ObjectInstance? target, IWindowOwner? owner)
    {
        NewTriggers triggers = NewTriggers.For(editor.Level.Settings, area, target, editor.Settings.Get(InterfaceSettings.AutoFillTriggerTypesForSwitchAndKey));
        TriggerWindowViewModel viewModel = CreateViewModel(editor, triggers.First);

        DialogHost.Show(viewModel, owner);

        if (viewModel.DialogResult == true)
            editor.Service<TriggerPlacing>().Place(room, area, triggers.Complete());
    }

    /// <summary>Creates the view model of the window for a trigger; its links to objects and rooms show them in the editor.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="trigger">The trigger.</param>
    /// <returns>The view model.</returns>
    public static TriggerWindowViewModel CreateViewModel(Editor editor, TriggerInstance trigger)
        => new(trigger, editor.Level)
        {
            SelectObject = editor.ShowObject,
            SelectRoom = editor.SelectRoom
        };
}
