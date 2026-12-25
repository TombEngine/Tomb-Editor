#nullable enable

using System;
using System.Linq;
using System.Numerics;
using TombEditor.Notifications;
using TombEditor.Objects;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.WPF.Input;
using Keys = TombLib.Input.EditorKey;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The bodies of the interactive commands that add objects: at the sectors that are selected, or where the user clicks next. Their entries in the command table are in
/// <see cref="ObjectInteractiveCommands"/>.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="picks">What the user picked: the texture, the items, the bookmark and the color.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="placing">Places objects.</param>
/// <param name="objects">The cores of the objects.</param>
internal sealed class ObjectPlacementCommands(
    LevelSession session,
    ISelectionService selection,
    IPickService picks,
    INotificationService notifications,
    EditorUndoManager history,
    ObjectPlacing placing,
    ObjectServices objects)
{
    /// <summary>
    /// Asks for a trigger over the selected sectors. It points at the bookmarked object when the command says so, when Shift is held or when no object with a position is selected, else at the selected one.
    /// </summary>
    /// <param name="usesBookmark">Whether the command is the one for the bookmarked object.</param>
    /// <param name="askForTrigger">Lets the user edit the trigger over the sectors for an object, or for none, and places it.</param>
    public void AddTrigger(bool usesBookmark, Action<RectangleInt2, ObjectInstance?> askForTrigger)
    {
        if (!InteractiveChecks.AreSectorsSelected(selection, notifications) || !RectangularRegion.TryRequire(notifications, selection.Sectors.Region, "Adding a trigger", out RectangleInt2 area))
            return;

        usesBookmark |= KeyboardState.ModifierKeys.HasFlag(Keys.Shift) || selection.Object is not PositionBasedObjectInstance;
        askForTrigger(area, usesBookmark ? picks.Bookmark : selection.Object);
    }

    /// <summary>Starts the placement mode for a kind of object.</summary>
    /// <param name="kind">The kind.</param>
    public void BeginPlacement(AddableObjectKind kind)
        => CommandRefusedException.ReportOn(notifications, () => objects.BeginPlacement(kind));

    /// <summary>Starts the placement mode for the item that is chosen in the item browser.</summary>
    public void BeginItemPlacement()
        => CommandRefusedException.ReportOn(notifications, objects.BeginItemPlacement);

    /// <summary>Places a box volume over the selected area, for TombEngine levels only, and lets the user edit it.</summary>
    /// <param name="editVolume">Lets the user edit the volume.</param>
    public void AddBoxVolumeInSelectedArea(Action<VolumeInstance> editVolume)
    {
        if (!InteractiveChecks.IsSupported(notifications, session.Level.Settings.Engine.Objects.HasVolumes, "Volume") || !InteractiveChecks.AreSectorsSelected(selection, notifications) || selection.Room is not { } room)
            return;

        RectangleInt2 area = selection.Sectors.Bounds;

        var box = new BoxVolumeInstance
        {
            Size = new Vector3(area.Width + 1, 1.0f, area.Height + 1) * Level.SectorSizeUnit,
            EventSet = session.Level.Settings.VolumeEventSets.FirstOrDefault()
        };

        placing.Place(room, (Vector2)(area.Start + area.End) / 2.0f, box);
        box.Position += new Vector3(0.0f, Level.HalfSectorSizeUnit, 0.0f); // The box stands on the floor.
        history.PushObjectCreated(box);

        editVolume(box);
    }

    /// <summary>Adds ghost blocks to the selected sectors.</summary>
    public void AddGhostBlocksToSelection()
    {
        if (!InteractiveChecks.AreSectorsSelected(selection, notifications) || selection.Room is not { } room)
            return;

        CommandRefusedException.ReportOn(notifications, () => objects.AddGhostBlocks(room, selection.Sectors.Region));
    }
}
