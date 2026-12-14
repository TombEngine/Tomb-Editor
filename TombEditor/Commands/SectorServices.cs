#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Composition;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombEditor.Commands;

/// <summary>
/// The cores of the Geometry and Sectors commands (<see cref="ISectorServices"/>). Each core finds its room by the slot, checks the rectangle, and calls the <see cref="EditorActions"/> method that
/// the legacy command called, so both paths push the same undo instances and raise the same events.
/// </summary>
/// <remarks>
/// <para>
/// The editor comes from the <see cref="EditorAccessor"/> and is read when a core runs. The <see cref="EditorActions"/> methods still reach the editor through <see cref="Editor.Instance"/>
/// (their honest limit: they are static), so the editor of the accessor must be that instance in production, as it is in every test of the editor.
/// </para>
/// <para>
/// <b>Random source.</b> The random cores take an optional seed. A run with a seed is repeatable (a test or an agent can ask for the same result again); a run without one is as unseeded as the
/// legacy commands, which use a new <see cref="Random"/> each time.
/// </para>
/// </remarks>
public sealed class SectorServices : ISectorServices
{
    private readonly EditorAccessor _editor;

    /// <summary>
    /// Initializes a new instance of the <see cref="SectorServices"/> class.
    /// </summary>
    /// <param name="editor">Gives the editor that the cores change.</param>
    public SectorServices(EditorAccessor editor)
        => _editor = editor;

    /// <inheritdoc />
    public int GetSlot(Room room)
    {
        int slot = Array.IndexOf(_editor.Current.Level.Rooms, room);

        return slot >= 0 ? slot : throw new CommandInvalidArgumentsException($"The room {room.Name} is not a room of the level.");
    }

    /// <inheritdoc />
    public SectorEditResult Raise(RaiseArguments arguments)
    {
        if (arguments.Amount == 0)
            throw new CommandInvalidArgumentsException("The amount must not be zero: a change of nothing would still be recorded as a step.");

        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        EditorActions.EditSectorGeometry(room, area, arguments.Arrow, arguments.Part, arguments.Amount, arguments.Smooth, arguments.OppositeDiagonal);

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult Randomize(RandomizeArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);
        var random = arguments.Seed is { } seed ? new Random(seed) : new Random();
        float strength = ToStrength(arguments.Direction);

        if (arguments.Sharp)
            EditorActions.SharpRandom(room, area, strength, ToPart(arguments.Surface), random);
        else
            EditorActions.SmoothRandom(room, area, strength, ToPart(arguments.Surface), random);

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult Realign(SurfaceStepArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        EditorActions.RealignToStepHeight(room, area, ToPart(arguments.Surface), GetStepHeight(arguments));

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult ConvertToQuads(SurfaceStepArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        EditorActions.ConvertAreaToQuads(room, area, ToPart(arguments.Surface), GetStepHeight(arguments));

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult Smooth(SurfaceStepArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        EditorActions.SmoothArea(room, area, ToPart(arguments.Surface), GetStepHeight(arguments));

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult Average(SurfaceStepArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        EditorActions.AverageSectors(room, area, ToPart(arguments.Surface), GetStepHeight(arguments));

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult FlipSplit(FlipSplitArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        if (ToPart(arguments.Surface) == SectorVerticalPart.QA)
            EditorActions.FlipFloorSplit(room, area);
        else
            EditorActions.FlipCeilingSplit(room, area);

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult GridWalls(GridWallsArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        if (arguments.Squares)
            EditorActions.GridWallsSquares(room, area, arguments.FiveDivisions);
        else
            EditorActions.GridWalls(room, area, arguments.FiveDivisions);

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult Flatten(FlattenArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        EditorActions.FlattenRoomArea(room, area, null, ToPart(arguments.Surface) == SectorVerticalPart.WS, false, true);

        return Result(arguments.Room, area);
    }

    /// <inheritdoc />
    public SectorEditResult Reset(ResetGeometryArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        EditorActions.FlattenRoomArea(room, area, null, false, true, false);
        EditorActions.FlattenRoomArea(room, area, null, true, true, true, true);

        return Result(arguments.Room, area);
    }

    /// <inheritdoc />
    public SectorEditResult AddPortal(AddPortalArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        if (room.CornerSelected(area))
            throw new CommandRefusedException(EditorActions.PortalCornerMessage, PopupType.Error);

        List<Tuple<PortalDirection, Room>> candidates = EditorActions.FindPortalCandidates(room, area);

        if (arguments.Destination is { } destinationSlot)
        {
            Room destination = GetRoom(destinationSlot);

            candidates.RemoveAll(candidate => candidate.Item2 != destination);
        }

        if (candidates.Count > 1)
        {
            string slots = string.Join(", ", candidates.Select(candidate => GetSlot(candidate.Item2)).Distinct());

            throw new CommandRefusedException(
                $"More than one possible room can be connected (slots {slots}). Pass the slot of the room as 'destination'.",
                PopupType.Error);
        }

        if (candidates.Count != 1)
            throw new CommandRefusedException(EditorActions.PortalNoCandidatesMessage, PopupType.Error);

        EditorActions.CreatePortal(room, area, candidates[0].Item1, candidates[0].Item2);

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult SetKind(SetSectorKindArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        switch (arguments.Kind)
        {
            case SectorKind.Floor:
                EditorActions.SetFloor(room, area);
                break;

            case SectorKind.Ceiling:
                EditorActions.SetCeiling(room, area);
                break;

            case SectorKind.Wall:
                EditorActions.SetWall(room, area);
                break;

            default:
                throw new CommandInvalidArgumentsException($"The kind {arguments.Kind} is not known.");
        }

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult SetFlag(SetSectorFlagArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);
        TRVersion.Game version = _editor.Current.Level.Settings.GameVersion;

        (SectorFlags flag, bool supported, string feature) = arguments.Flag switch
        {
            SectorFlag.Box => (SectorFlags.Box, true, string.Empty),
            SectorFlag.Death => (SectorFlags.DeathFire, true, string.Empty),
            SectorFlag.Monkeyswing => (SectorFlags.Monkey, version.SupportsMonkeySwing(), "Monkeyswing"),
            SectorFlag.ClimbNorth => (SectorFlags.ClimbPositiveZ, version.SupportsClimbing(), "Climbing"),
            SectorFlag.ClimbEast => (SectorFlags.ClimbPositiveX, version.SupportsClimbing(), "Climbing"),
            SectorFlag.ClimbSouth => (SectorFlags.ClimbNegativeZ, version.SupportsClimbing(), "Climbing"),
            SectorFlag.ClimbWest => (SectorFlags.ClimbNegativeX, version.SupportsClimbing(), "Climbing"),
            SectorFlag.NotWalkable => (SectorFlags.NotWalkableFloor, true, string.Empty),
            SectorFlag.Beetle => (SectorFlags.Beetle, version >= TRVersion.Game.TR3, "This flag"),
            SectorFlag.TriggerTriggerer => (SectorFlags.TriggerTriggerer, version >= TRVersion.Game.TR3, "This flag"),
            _ => throw new CommandInvalidArgumentsException($"The flag {arguments.Flag} is not known.")
        };

        if (!supported)
            throw new CommandRefusedException(feature + " is not supported in current game version.", PopupType.Info);

        EditorActions.ToggleSectorFlag(room, area, flag);

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult SetDiagonal(SetDiagonalArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        switch (arguments.Target)
        {
            case DiagonalTarget.FloorStep:
                EditorActions.SetDiagonalFloorSplit(room, area);
                break;

            case DiagonalTarget.CeilingStep:
                EditorActions.SetDiagonalCeilingSplit(room, area);
                break;

            case DiagonalTarget.Wall:
                EditorActions.SetDiagonalWall(room, area);
                break;

            default:
                throw new CommandInvalidArgumentsException($"The diagonal target {arguments.Target} is not known.");
        }

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    /// <inheritdoc />
    public SectorEditResult ToggleForceFloorSolid(SectorAreaArguments arguments)
    {
        (Room room, RectangleInt2 area) = Resolve(arguments.Room, arguments.Area);

        EditorActions.ToggleForceFloorSolid(room, area);

        return new SectorEditResult(arguments.Room, arguments.Area);
    }

    private static SectorVerticalPart ToPart(SectorLayer surface)
    {
        return surface switch
        {
            SectorLayer.Floor => SectorVerticalPart.QA,
            SectorLayer.Ceiling => SectorVerticalPart.WS,
            _ => throw new CommandInvalidArgumentsException($"The surface {surface} is not known.")
        };
    }

    private static float ToStrength(VerticalDirection direction)
    {
        return direction switch
        {
            VerticalDirection.Up => 1.0f,
            VerticalDirection.Down => -1.0f,
            _ => throw new CommandInvalidArgumentsException($"The direction {direction} is not known.")
        };
    }

    private static SectorEditResult Result(int room, RectangleInt2 area)
        => new(room, new SectorRect(area.X0, area.Y0, area.X1, area.Y1));

    private int GetStepHeight(SurfaceStepArguments arguments)
    {
        if (arguments.StepHeight is not { } stepHeight)
            return _editor.Current.IncrementReference;

        return stepHeight > 0 ? stepHeight : throw new CommandInvalidArgumentsException($"The step height {stepHeight} must be greater than zero.");
    }

    private Room GetRoom(int slot)
    {
        Room?[] rooms = _editor.Current.Level.Rooms;

        if (slot < 0 || slot >= rooms.Length || rooms[slot] is not { } room)
            throw new CommandInvalidArgumentsException($"Room {slot} does not exist. Pass the slot of a room of the level, from 0 to {rooms.Length - 1}.");

        return room;
    }

    // Without a rectangle the area is the whole room without its border sectors, which is what the flatten commands take when nothing is selected.
    private (Room Room, RectangleInt2 Area) Resolve(int slot, SectorRect? rectangle)
    {
        Room room = GetRoom(slot);

        return (room, rectangle is null ? room.LocalArea.Inflate(-1) : GetArea(slot, room, rectangle));
    }

    private static RectangleInt2 GetArea(int slot, Room room, SectorRect rectangle)
    {
        string described = $"({rectangle.X0}, {rectangle.Z0})-({rectangle.X1}, {rectangle.Z1})";

        if (rectangle.X0 > rectangle.X1 || rectangle.Z0 > rectangle.Z1)
            throw new CommandInvalidArgumentsException($"The area {described} is empty: the lowest corner must not be above the highest.");

        if (rectangle.X0 < 0 || rectangle.Z0 < 0 || rectangle.X1 >= room.NumXSectors || rectangle.Z1 >= room.NumZSectors)
        {
            throw new CommandInvalidArgumentsException(
                $"The area {described} is not inside room {slot}, which has the sectors (0, 0)-({room.NumXSectors - 1}, {room.NumZSectors - 1}).");
        }

        return new RectangleInt2(rectangle.X0, rectangle.Z0, rectangle.X1, rectangle.Z1);
    }
}
