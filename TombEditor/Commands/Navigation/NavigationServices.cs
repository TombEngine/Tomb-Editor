#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands.Objects;
using TombEditor.Modes;
using TombEditor.Navigation;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Commands.Navigation;

/// <summary>
/// The cores of the Navigation commands over the editor. The camera target is computed without the renderer (<see cref="ViewFocus"/>) and handed to the 3D view as a request
/// (<see cref="ICameraRequests.FocusCamera"/>), which the view applies to its camera.
/// </summary>
/// <remarks>
/// A focus selects what it shows: the room becomes the selected room (the editor clears the sector selection when the selected room changes), an area becomes the sector selection, and an
/// object becomes the selected object. It changes no level data and makes no undo step. The editor mode stays as the user set it. <see cref="Selection"/> reads the selection of the user
/// through <see cref="ISelectionService"/> and changes nothing.
/// </remarks>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="navigation">Selects rooms for the user.</param>
/// <param name="camera">Moves the camera of the 3D view.</param>
/// <param name="modes">The mode of the editor, which tells whether the 3D view is shown.</param>
/// <param name="lookup">Finds the objects and the rooms that the arguments name.</param>
public sealed class NavigationServices(
    LevelSession session,
    ISelectionService selection,
    RoomNavigation navigation,
    ICameraRequests camera,
    IModeService modes,
    ObjectLookup lookup)
    : INavigationServices
{
    /// <inheritdoc />
    public FocusResult Focus(FocusArguments arguments)
    {
        Level level = session.Level;

        if (arguments.Object is { } target)
        {
            if (arguments.Room is not null || arguments.Area is not null)
                throw new CommandInvalidArgumentsException("Give either object, or room with an optional area, not both: the object names its room.");

            ObjectInstance instance = lookup.Resolve(target);
            Room objectRoom = instance.Room ?? throw new CommandInvalidArgumentsException("The object is not part of a room.");

            navigation.SelectRoom(objectRoom);
            selection.SelectObject(instance);

            ObjectSummary? summary = new ObjectAddressBook(level).Find(instance)?.Summary;

            return Show(objectRoom, ViewFocus.OfObject(instance, objectRoom), null, summary);
        }

        if (arguments.Room is not { } slot)
            throw new CommandInvalidArgumentsException("Give room (with an optional area) or object.");

        Room room = RoomLookup.Get(level, slot);

        navigation.SelectRoom(room);

        if (arguments.Area is not { } rectangle)
            return Show(room, ViewFocus.OfRoom(room), null, null);

        RectangleInt2 area = rectangle.ToArea(slot, room);

        selection.SelectSectors(new SectorSelection { Region = area });

        return Show(room, ViewFocus.OfArea(room, area), SectorRect.From(area), null);
    }

    /// <inheritdoc />
    public SelectionResult Selection()
    {
        Level level = session.Level;
        Room? room = selection.Room;

        int[] rooms = [.. selection.Rooms.Select(selected => Array.IndexOf(level.Rooms, selected)).Where(static index => index >= 0)];
        int index = room is null ? -1 : Array.IndexOf(level.Rooms, room);
        int? slot = index >= 0 ? index : null;

        // The sectors belong to the selected room; without it they mean nothing.
        SectorSelection sectors = selection.Sectors;
        bool hasSectors = slot is not null && sectors.Valid;
        IReadOnlyList<SectorRect>? allCells = hasSectors ? SectorRect.CellsOf(sectors.Region) : null;
        (IReadOnlyList<SectorRect>? cells, int moreCells) = allCells is null ? (null, 0) : AnswerPage.Take(allCells, 0, SectorRect.MaxCells, SectorRect.MaxCells);

        var book = new ObjectAddressBook(level);
        ObjectAddressBook.Entry? selected = null;
        IReadOnlyList<ObjectSummary>? group = null;
        int moreGrouped = 0;

        IReadOnlyList<ObjectInstance> selectedObjects = selection.GetSingleObjects();

        if (selectedObjects.Count > 1)
        {
            ObjectSummary[] grouped = [.. selectedObjects.Select(instance => book.Find(instance)?.Summary).OfType<ObjectSummary>().OrderBy(static summary => summary.Room).ThenBy(static summary => summary.Index)];

            (group, moreGrouped) = AnswerPage.Take(grouped, 0, AnswerPage.MaxLimit);
        }
        else if (selectedObjects is [{ } instance])
        {
            selected = book.Find(instance);
        }

        var result = new SelectionResult(
            slot,
            room?.Name,
            rooms,
            hasSectors ? SectorRect.From(sectors.Bounds) : null,
            cells,
            moreCells,
            hasSectors && sectors.Region.HasHalves,
            selected?.Summary,
            selected?.Fingerprint,
            group,
            moreGrouped,
            modes.Mode is not EditorMode.Map2D,
            string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    private FocusResult Show(Room room, ViewFocus focus, SectorRect? area, ObjectSummary? selected)
    {
        camera.FocusCamera(focus);

        return new FocusResult(
            RoomLookup.GetSlot(session.Level, room),
            room.Name,
            area,
            selected,
            new WorldPoint(focus.Target.X, focus.Target.Y, focus.Target.Z),
            focus.Distance,
            modes.Mode is not EditorMode.Map2D);
    }
}
