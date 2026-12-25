#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;
using TombLib.Utils;
using TombLib.Wad.Catalog;

namespace TombEditor.Commands;

/// <summary>
/// The cores of the Rooms commands that make or move rooms: each one works on rooms that are named by their slot in <c>Level.Rooms</c>, with explicit arguments. A core shows no dialog and no toast,
/// and pushes the undo instances that the interactive command pushed. <see cref="RoomShapeServices"/>, <see cref="RoomPropertyServices"/> and <see cref="RoomSelectionServices"/> hold the other cores of rooms.
/// </summary>
/// <remarks>
/// <para>
/// A core throws <see cref="Nickelony.Toolkit.Commands.CommandInvalidArgumentsException"/> for a slot that holds no room, an area that is not inside the room or an argument out of range, and
/// <see cref="CommandRefusedException"/> for a state that cannot take the change (a locked room, a feature that the game version lacks, a level that has no free slot). The interactive wrapper
/// of the command turns the refusal into the toast that the old command showed.
/// </para>
/// <para>
/// <b>What a core does beyond the rooms that it is given.</b> The cores do what the commands of the menu do, so some of them reach further than their arguments:
/// </para>
/// <list type="bullet">
/// <item><description>The cores of the user (<see cref="UserRoomServices"/>) select what they made: <see cref="Add"/> and <see cref="Duplicate"/> select the new room, and so does <see cref="CreateAdjoining"/> when the room that it is given is the selected room (or its flip room). The cores of the agent (<see cref="AgentRoomServices"/>) leave the selection alone and answer the slot.</description></item>
/// <item><description><see cref="RoomShapeServices.Delete"/> removes the triggers in other rooms that point at the rooms, moves the selection to the previous room or to the first room that is left, and rebuilds the rooms that the deleted rooms were connected to.</description></item>
/// <item><description><see cref="Transform"/> makes new rooms in the same slots. The cores of the user select them and reset the camera; the cores of the agent leave the selection and the camera alone, except that a selected room that was transformed is swapped for its new room in the selection (a fix-up, because the old room is gone).</description></item>
/// <item><description><see cref="RoomShapeServices.Merge"/> empties the slots of the rooms that were merged into the first one, with the slots of their flip rooms.</description></item>
/// <item><description><see cref="RoomShapeServices.Split"/> also splits the flip room, which takes a second slot (its slot is in the answer), and clears the selection of sectors when the room is the selected one.</description></item>
/// <item><description><see cref="RoomShapeServices.Crop"/> moves or clears the selection of sectors of the room, and <see cref="Move"/> rebuilds the rooms that are connected to the rooms that move vertically.</description></item>
/// <item><description><see cref="RoomSelectionServices.SelectConnected"/>, <see cref="RoomSelectionServices.SelectWhere"/>, <see cref="RoomSelectionServices.SelectByTags"/>, <see cref="RoomSelectionServices.SelectPrevious"/> and <see cref="RoomSelectionServices.SwitchFlip"/> only change the selection of the editor (and may reset the camera). They are no step of the undo history.</description></item>
/// </list>
/// <para>
/// A slot is free again after a delete or a merge, and <see cref="Add"/>, <see cref="Duplicate"/>, <see cref="RoomShapeServices.Split"/> and <see cref="CreateAdjoining"/> take the first free slot. An address that was
/// read before such a command can name another room afterwards, so an agent reads the answers again.
/// </para>
/// <para>
/// Every command that makes a room is refused as unavailable when the level has no free slot, before it changes anything.
/// </para>
/// </remarks>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="newRooms">Makes and copies rooms.</param>
/// <param name="roomMoves">Moves rooms.</param>
/// <param name="roomTransforms">Rotates and mirrors rooms.</param>
/// <param name="adjoiningRooms">Makes rooms next to rooms.</param>
/// <param name="selectResults">Whether the cores select what they made or moved, as the commands of the menu and the keys do.</param>
public abstract class RoomServices(
    LevelSession session,
    ISelectionService selection,
    EditorUndoManager history,
    NewRooms newRooms,
    RoomMoves roomMoves,
    RoomTransforms roomTransforms,
    AdjoiningRooms adjoiningRooms,
    bool selectResults)
{
    private const int MaxVerticalDepth = 64 * Level.FullClickHeight;
    private const int MaxMoveSectors = 1024;
    private const int MaxMoveUnits = MaxMoveSectors * Level.FullClickHeight;

    private Level Level
        => session.Level;

    /// <summary>Adds a new room in a free slot, and selects it when the service selects results.</summary>
    /// <param name="arguments">The arguments.</param>
    public RoomResult Add(AddRoomArguments arguments)
    {
        Room?[] rooms = Level.Rooms;
        int slot;

        if (arguments.Slot is { } requested)
        {
            if (requested < 0 || requested >= rooms.Length)
                throw new CommandInvalidArgumentsException($"Slot {requested} is not a slot of the level. Pass a slot from 0 to {rooms.Length - 1}.");

            slot = rooms[requested] is null ? requested : throw new CommandInvalidArgumentsException($"Slot {requested} already holds a room.");
        }
        else
        {
            slot = Array.FindIndex(rooms, static room => room is null);
        }

        if (slot < 0)
            throw new CommandRefusedException(FreeRoomSlots.FullLevelMessage, PopupType.Error);

        newRooms.Make(slot, selectResults);

        return new RoomResult(slot);
    }

    /// <summary>Copies a room into a free slot, and selects the copy when the service selects results.</summary>
    /// <param name="arguments">The arguments.</param>
    public RoomResult Duplicate(RoomArguments arguments)
    {
        Room copy = newRooms.Copy(RoomLookup.Get(Level, arguments.Room));

        if (selectResults)
            selection.SelectRooms([copy]);

        return new RoomResult(RoomLookup.GetSlot(Level, copy));
    }

    /// <summary>Moves rooms, with their flip rooms.</summary>
    /// <param name="arguments">The arguments.</param>
    public RoomsResult Move(MoveRoomsArguments arguments)
    {
        List<Room> rooms = RoomLookup.GetAll(Level, arguments.Rooms);
        var delta = new VectorInt3(arguments.X, arguments.Y, arguments.Z);

        if (delta == VectorInt3.Zero)
            throw new CommandInvalidArgumentsException("The move has no distance. Pass x, y or z.");

        bool tooFar = delta.X is < -MaxMoveSectors or > MaxMoveSectors || delta.Z is < -MaxMoveSectors or > MaxMoveSectors || delta.Y is < -MaxMoveUnits or > MaxMoveUnits;

        if (tooFar)
            throw new CommandInvalidArgumentsException($"The move is too far: x and z are at most {MaxMoveSectors} sectors, y at most {MaxMoveUnits} units.");

        // The step of the toolbar moves the rooms of the user; only an agent is held to whole clicks. A move that brings rooms back to whole clicks is what the check of the level asks for.
        if (!selectResults && !rooms.All(room => (room.Position.Y + delta.Y) % Level.FullClickHeight == 0))
            WholeClicks.Require(Level, delta.Y, "The move on y", arguments.VisualOffset);

        List<Room> all = [.. rooms.SelectMany(static room => room.Versions).Distinct()];

        // Don't move rooms if any of them is locked.
        if (all.Any(static room => room.Properties.Locked))
        {
            string locked = string.Join(" ,", all.Where(static room => room.Properties.Locked).Select(static room => room.Name));

            throw new CommandRefusedException("Can't move rooms because some rooms are locked.\nLocked rooms: " + locked, PopupType.Info);
        }

        // Rooms that are connected to rooms that stay would end up with portals that do not meet, so the rooms may not move sideways then.
        if ((delta.X != 0 || delta.Z != 0) && all.Any(room => room.Portals.Any(portal => !all.Contains(portal.AdjoiningRoom))))
        {
            throw new CommandRefusedException(
                "Can't perform room movement because there are other rooms\nconnected to selected. Remove portals and try again.",
                PopupType.Warning);
        }

        history.PushRoomsMoved(all, delta);
        roomMoves.Move(all, delta);

        return new RoomsResult(RoomLookup.GetSlots(Level, all));
    }

    /// <summary>Rotates or mirrors rooms together, and selects them when the service selects results (see the remarks for what the service of the agent does).</summary>
    /// <param name="arguments">The arguments.</param>
    public RoomsResult Transform(TransformRoomsArguments arguments)
    {
        List<Room> rooms = RoomLookup.GetAll(Level, arguments.Rooms);
        IReadOnlyList<PortalInstance>? outsidePortals = null;

        var transformation = arguments.Transformation switch
        {
            RoomTransformation.RotateClockwise => new RectTransformation { QuadrantRotation = -1 },
            RoomTransformation.RotateCounterClockwise => new RectTransformation { QuadrantRotation = 1 },
            RoomTransformation.MirrorX => new RectTransformation { MirrorX = true },
            RoomTransformation.MirrorZ => new RectTransformation { MirrorX = true, QuadrantRotation = 2 },
            _ => throw new CommandInvalidArgumentsException($"The transformation {arguments.Transformation} is not known.")
        };

        IReadOnlyList<Room>? transformed = roomTransforms.Transform(
            rooms,
            transformation,
            portals =>
            {
                outsidePortals = portals;

                return arguments.RemoveOutsidePortals;
            },
            selectResults);

        if (transformed is null)
        {
            string portals = string.Join("\n", outsidePortals ?? Array.Empty<PortalInstance>());

            throw new CommandRefusedException(
                "The rooms can't have portals to the outside. Pass removeOutsidePortals to remove all portals to the outside. Portals to remove: " + portals,
                PopupType.Warning);
        }

        return new RoomsResult(RoomLookup.GetSlots(Level, transformed));
    }

    /// <summary>Creates a room next to a room, connected by a portal.</summary>
    /// <param name="arguments">The arguments.</param>
    public RoomResult CreateAdjoining(CreateAdjoiningRoomArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        bool vertical = arguments.Side is RoomSide.Up or RoomSide.Down;

        PortalDirection direction = ToPortalDirection(arguments.Side);

        int depth = arguments.Depth ?? (vertical ? Room.DefaultHeight : 12);

        if (vertical)
        {
            if (depth < Level.FullClickHeight || depth > MaxVerticalDepth || depth % Level.FullClickHeight != 0)
            {
                throw new CommandInvalidArgumentsException(
                    $"The depth {depth} must be a whole number of clicks (a multiple of {Level.FullClickHeight}) from {Level.FullClickHeight} to {MaxVerticalDepth} units.");
            }
        }
        else
        {
            // The new room is the depth and two border sectors long. The cap keeps an engine that has no limit from allocating a room that no level needs.
            int limit = Level.Settings.Engine.LimitOf(Limit.RoomDimensions);
            int maxDepth = Math.Min(limit, RoomResize.MaxOversizedDimensions) - 2;

            if (depth < 1 || depth > maxDepth)
                throw new CommandInvalidArgumentsException($"The depth {depth} must be from 1 to {maxDepth} sectors.");
        }

        SectorSelection sectors = arguments.Area is { } rectangle
            ? new SectorSelection { Region = rectangle.ToArea(arguments.Room, room) }
            : SectorSelection.None;

        return new RoomResult(RoomLookup.GetSlot(Level, adjoiningRooms.Make(room, sectors, direction, true, depth, selectResults)));
    }

    /// <summary>
    /// Gets the direction of the portal of a room at a side.
    /// </summary>
    /// <param name="side">The side.</param>
    /// <returns>The direction.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The side is not known.</exception>
    internal static PortalDirection ToPortalDirection(RoomSide side)
        => side switch
        {
            RoomSide.Up => PortalDirection.Ceiling,
            RoomSide.Down => PortalDirection.Floor,
            RoomSide.Left => PortalDirection.WallNegativeX,
            RoomSide.Right => PortalDirection.WallPositiveX,
            RoomSide.Front => PortalDirection.WallPositiveZ,
            RoomSide.Back => PortalDirection.WallNegativeZ,
            _ => throw new CommandInvalidArgumentsException($"The side {side} is not known.")
        };
}
