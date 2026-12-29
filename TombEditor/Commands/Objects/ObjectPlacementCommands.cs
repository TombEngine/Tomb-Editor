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
/// The bodies of the interactive commands that add objects and place Lara: at the sectors that are selected, or where the user clicks next. Their entries in the command table are in
/// <see cref="ObjectInteractiveCommands"/>.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="picks">What the user picked: the texture, the items, the bookmark and the color.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="placing">Places objects.</param>
/// <param name="objects">Makes objects.</param>
/// <param name="clicks">Starts the placement of an object by a click.</param>
internal sealed class ObjectPlacementCommands(
    LevelSession session,
    ISelectionService selection,
    IPickService picks,
    INotificationService notifications,
    EditorUndoManager history,
    ObjectPlacing placing,
    ObjectServices objects,
    ObjectClickPlacement clicks)
{
    /// <summary>
    /// Asks for a trigger over the selected sectors. It points at the bookmarked object when the command says so, when Shift is held or when no object with a position is selected, else at the selected one.
    /// </summary>
    /// <param name="usesBookmark">Whether the command is the one for the bookmarked object.</param>
    /// <param name="askForTrigger">Lets the user edit the trigger over the sectors for an object, or for none, and places it.</param>
    /// <returns><see langword="false"/> when it did nothing.</returns>
    public bool AddTrigger(bool usesBookmark, Func<RectangleInt2, ObjectInstance?, bool> askForTrigger)
    {
        if (!InteractiveChecks.AreSectorsSelected(selection, notifications) || !RectangularRegion.TryRequire(notifications, selection.Sectors.Region, "Adding a trigger", out RectangleInt2 area))
            return false;

        usesBookmark |= KeyboardState.ModifierKeys.HasFlag(Keys.Shift) || selection.Object is not PositionBasedObjectInstance;
        return askForTrigger(area, usesBookmark ? picks.Bookmark : selection.Object);
    }

    /// <summary>Starts the placement mode for a kind of object.</summary>
    /// <param name="kind">The kind.</param>
    public void BeginPlacement(AddableObjectKind kind)
        => CommandRefusedException.ReportOn(notifications, () => clicks.BeginPlacement(kind));

    /// <summary>Starts the placement mode for the item that is chosen in the item browser.</summary>
    public void BeginItemPlacement()
        => CommandRefusedException.ReportOn(notifications, clicks.BeginItemPlacement);

    /// <summary>Starts the placement mode for the imported geometry that is chosen in the imported geometry browser, or for the first one of the level when none is chosen.</summary>
    public void BeginImportedGeometryPlacement()
        => clicks.BeginImportedGeometryPlacement();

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

    /// <summary>Moves Lara to the selected sectors.</summary>
    public void MoveLara()
    {
        if (!InteractiveChecks.AreSectorsSelected(selection, notifications) || selection.Room is not { } room)
            return;

        // Lara goes to the start corner of the selection when it is selected (for a shape, the lowest corner of its bounds), else to its first sector.
        SectorSelection sectors = selection.Sectors;
        VectorInt2 target = sectors.Region.Contains(sectors.Start) ? sectors.Start : sectors.Region.SectorsWidened().First();

        MoveLara(room, target);
    }

    /// <summary>Moves Lara to a sector, or adds her to a level that has none.</summary>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    public void MoveLara(Room room, VectorInt2 sector)
        => CommandRefusedException.ReportOn(notifications, () => objects.MoveLara(room, sector));
}
