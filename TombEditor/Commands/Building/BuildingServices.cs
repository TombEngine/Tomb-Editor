#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Spatial;
using TombEditor.Composition;
using TombEditor.Rooms;
using TombEditor.Triggers;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Placeables;
using TombLib.LevelData.Analysis.Portals;
using TombLib.LevelData.Building;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombEditor.Commands.Building;

/// <summary>
/// The cores of the building blocks (<see cref="IBuildingServices"/>): each one plans its block with the planners of <c>TombLib.LevelData.Building</c>, which
/// check everything before a change, and then runs the editor operations that the low-level commands run: <see cref="AdjoiningRooms.Make"/>
/// (<c>rooms.create-adjoining</c>), <see cref="RoomPortals.Create"/> (<c>geometry.add-portal</c>), the floor heights of an area with a geometry undo
/// step (as <c>geometry.flatten</c>), <see cref="IObjectServices.Place"/> (<c>objects.add</c>) and <see cref="TriggerPlacing"/>. The command run
/// gathers their undo steps into one, named after the command.
/// </summary>
/// <remarks>
/// The movement limits are those of the level (<see cref="LevelSettings.MovementProfile"/>), read in one place, <see cref="ProfileOf"/>. The editor operations still reach the editor through <see cref="Editor.Instance"/>, so the
/// editor of the accessor must be that instance, as for the other groups.
/// </remarks>
/// <param name="editor">Gives the editor whose level the blocks change.</param>
/// <param name="sectors">Reads the sectors back, for the fingerprint of an area that a block reshaped.</param>
/// <param name="rooms">Reads a room back, for the corridor room.</param>
/// <param name="objects">Places objects with the checks of the editor and gives their addresses.</param>
public sealed class BuildingServices(EditorAccessor editor, ISectorServices sectors, IRoomServices rooms, IObjectServices objects) : IBuildingServices
{
    private Editor Current
        => editor.Current;

    private Level Level
        => Current.Level;

    /// <inheritdoc />
    public CorridorAnswer Corridor(CorridorArguments arguments)
    {
        Room from = BaseRoom(arguments.From);
        Room to = BaseRoom(arguments.To);

        if (from == to)
            throw new CommandInvalidArgumentsException($"Both rooms are room {arguments.From}. Pass two different rooms.");

        RequirePositive(arguments.Width, "width", "sectors");
        RequirePositive(arguments.Height, "height", "world units");

        MovementProfile profile = ProfileOf(Level);
        int maxRoomSectors = Math.Min(Level.Settings.Engine.LimitOf(Limit.RoomDimensions), RoomResize.MaxOversizedDimensions);
        CorridorPlan plan = Plan(() => CorridorPlanner.Plan(from, to, arguments.Width, arguments.Height, arguments.Floor, arguments.At, profile, Grain, maxRoomSectors));
        PortalDirection toward = WallToward(plan.Along);

        var textures = new FaceTextureWatch(Level, from, to);
        Room corridor = new AdjoiningRooms(Current).Make(from, new SectorSelection { Region = plan.FromStrip }, toward, grid: false, plan.Length, select: false);

        if (corridor.SectorPos != plan.SectorPosition || corridor.NumXSectors != plan.SizeX || corridor.NumZSectors != plan.SizeZ)
            throw new InvalidOperationException("The corridor room was not made where the plan put it.");

        Current.UndoManager.PushGeometryChanged(corridor);
        plan.ShapeCorridor(corridor);
        new RoomRebuild(Current).RebuildArea(corridor, corridor.LocalArea);
        new RoomPortals(Current).Create(corridor, plan.FarStrip, toward, to, resetSelection: false);

        var book = new ObjectAddressBook(Level);

        return new CorridorAnswer(
            rooms.Get(new RoomArguments(RoomLookup.GetSlot(Level, corridor))),
            Headings.Of(plan.Along),
            plan.Length,
            plan.Width,
            plan.Floor,
            plan.Ceiling,
            plan.FromOpening,
            plan.ToOpening,
            plan.Crawl,
            PortalEntryOf(book, PortalAt(from, plan.FromStrip.Start, toward)),
            PortalEntryOf(book, PortalAt(to, plan.ToStrip.Start, PortalInstance.GetOppositeDirection(toward))),
            plan.Notes,
            MovementLimits.Of(profile),
            textures.FindUntextured(),
            textures.FindResized());
    }

    /// <inheritdoc />
    public ConnectRoomsAnswer ConnectRooms(ConnectRoomsArguments arguments)
    {
        Room from = BaseRoom(arguments.From);
        Room to = BaseRoom(arguments.To);

        if (from == to)
            throw new CommandInvalidArgumentsException($"Both rooms are room {arguments.From}. Pass two different rooms.");

        RectangleInt2? limit = arguments.Area?.ToArea(arguments.From, from);
        MovementProfile profile = ProfileOf(Level);
        ContactPlan plan = Plan(() => ContactPlanner.Plan(from, to, limit, profile));

        // The editor has its own test of where a portal fits (the heights of both rooms over the area); the block takes only what the editor takes.
        if (from.CornerSelected(plan.Area))
            throw new CommandRefusedException(SectorServices.PortalCornerMessage, PopupType.Warning);

        if (!PortalCandidates.Find(Level, from, plan.Area).Any(candidate => candidate.Item1 == plan.Direction && candidate.Item2 == to))
        {
            throw new CommandRefusedException(
                $"The editor takes no {plan.Direction} portal from room {arguments.From} to room {arguments.To} over ({plan.Area.X0}, {plan.Area.Y0})-({plan.Area.X1}, {plan.Area.Y1}): the heights of the rooms do not meet there.",
                PopupType.Warning);
        }

        var textures = new FaceTextureWatch(Level, from, to);

        new RoomPortals(Current).Create(from, plan.Area, plan.Direction, to, resetSelection: false);

        PortalInstance portal = PortalAt(from, plan.Area.Start, plan.Direction);
        PortalInstance opposite = portal.FindOppositePortal(from) ?? throw new InvalidOperationException("The new portal has no other side.");
        var book = new ObjectAddressBook(Level);

        return new ConnectRoomsAnswer(PortalEntryOf(book, portal), PortalEntryOf(book, opposite), plan.OpeningLowest, plan.OpeningHighest, plan.Notes, MovementLimits.Of(profile), textures.FindUntextured(), textures.FindResized());
    }

    /// <inheritdoc />
    public DoorAnswer Door(DoorArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        VectorInt2 sector = SectorIn(arguments.Room, room, arguments.X, arguments.Z);
        int openerSlot = arguments.OpenerRoom ?? arguments.Room;
        Room openerRoom = RoomLookup.Get(Level, openerSlot);
        TRVersion.Game game = Level.Settings.GameVersion;
        MovementProfile profile = ProfileOf(Level);
        uint doorId = ItemId(arguments.ItemId, "itemId");

        DoorPlan door = Plan(() =>
        {
            DoorPlanner.RequireCategory(game, doorId, "door", PlaceableCategory.Door);

            return DoorPlanner.Door(room, sector, Headings.ToDirection(arguments.Blocks), profile);
        });

        (RectangleInt2 area, WallFixturePlan? fixture, uint? openerId) = PlanOpener(arguments, openerSlot, openerRoom, door, room, game);

        // Everything is checked; from here on the editor changes the level.
        var doorInstance = new MoveableInstance { WadObjectId = new WadMoveableId(doorId), RotationY = door.RotationY };

        objects.Place(room, door.Sector, doorInstance);

        MoveableInstance? openerInstance = null;

        if (fixture is not null && openerId is { } id)
        {
            openerInstance = new MoveableInstance { WadObjectId = new WadMoveableId(id), RotationY = fixture.RotationY };
            objects.Place(openerRoom, fixture.Sector, openerInstance);
        }

        List<TriggerInstance> triggers = Triggers(arguments, area, doorInstance, openerInstance);

        new TriggerPlacing(Current).Place(openerRoom, area, triggers);

        var book = new ObjectAddressBook(Level);

        return new DoorAnswer(
            ResultOf(book, doorInstance),
            openerInstance is null ? null : ResultOf(book, openerInstance),
            [.. triggers.Select(trigger => ObjectDetailsReader.TriggerEntryOf(EntryOf(book, trigger), Level, book))],
            door.RotationY,
            new SectorRef(arguments.Room, door.BlockedSector.X, door.BlockedSector.Y),
            door.BlockedIsPortal,
            door.Notes,
            MovementLimits.Of(profile));
    }

    /// <inheritdoc />
    public RampAnswer Stairs(StairsArguments arguments)
    {
        RequirePositive(arguments.Rise, "rise", "world units; to go down, turn the direction around");

        return Ramp(arguments.Room, arguments.Area, (room, area, profile) => RampPlanner.Stairs(room, area, Headings.ToDirection(arguments.Up), arguments.Rise, arguments.Base, profile, Grain));
    }

    /// <inheritdoc />
    public RampAnswer Slope(SlopeArguments arguments)
    {
        RequirePositive(arguments.Rise, "rise", "world units; to go down, turn the direction around");

        return Ramp(arguments.Room, arguments.Area, (room, area, profile) => RampPlanner.Slope(room, area, Headings.ToDirection(arguments.Up), arguments.Rise, arguments.Slide, arguments.Base, profile, Grain));
    }

    /// <inheritdoc />
    public PitAnswer Pit(PitArguments arguments)
    {
        RequirePositive(arguments.Depth, "depth", "world units");

        (Room room, RectangleInt2 area) = Area(arguments.Room, arguments.Area);
        MovementProfile profile = ProfileOf(Level);
        PitPlan plan = Plan(() => HeightBlockPlanner.Pit(room, area, arguments.Depth, arguments.Deadly, arguments.Escapable, profile, Grain));

        FaceTextureWatch textures = Reshape(room, plan.Floor);

        return new PitAnswer(
            arguments.Room,
            arguments.Area,
            plan.Bottom,
            plan.Reference - plan.Bottom,
            plan.RimLowest,
            plan.RimHighest,
            plan.CanClimbOut,
            plan.FallHurts,
            plan.Deadly,
            plan.Notes,
            MovementLimits.Of(profile),
            FingerprintOf(arguments.Room, arguments.Area),
            textures.FindUntextured(),
            textures.FindResized());
    }

    /// <inheritdoc />
    public LedgeAnswer Ledge(LedgeArguments arguments)
    {
        RequirePositive(arguments.Height, "height", "world units");

        (Room room, RectangleInt2 area) = Area(arguments.Room, arguments.Area);
        MovementProfile profile = ProfileOf(Level);
        LedgePlan plan = Plan(() => HeightBlockPlanner.Ledge(room, area, arguments.Height, arguments.Reachable, profile, Grain));

        FaceTextureWatch textures = Reshape(room, plan.Floor);

        return new LedgeAnswer(
            arguments.Room,
            arguments.Area,
            plan.Top,
            plan.Top - plan.Reference,
            Finite(plan.Clearance),
            plan.Crawl,
            plan.GetUp,
            plan.Notes,
            MovementLimits.Of(profile),
            FingerprintOf(arguments.Room, arguments.Area),
            textures.FindUntextured(),
            textures.FindResized());
    }

    // The movement limits of Lara that every block is checked by, as the level sets them for its game: the one place that reads them.
    private static MovementProfile ProfileOf(Level level)
        => MovementProfile.Of(level.Settings);

    private int Grain
        => Level.Settings.Engine.Sectors.HeightGrain;

    // A refusal of a planner is a refusal of the command: nothing has changed, and the reason goes back to the agent.
    private static T Plan<T>(Func<T> plan)
    {
        try
        {
            return plan();
        }
        catch (BuildRefusedException refusal)
        {
            throw new CommandRefusedException(refusal.Message, PopupType.Warning);
        }
    }

    private static void Plan(Action check)
    {
        Plan(() =>
        {
            check();

            return true;
        });
    }

    private RampAnswer Ramp(int slot, SectorRect rectangle, Func<Room, RectangleInt2, MovementProfile, RampPlan> planner)
    {
        (Room room, RectangleInt2 area) = Area(slot, rectangle);
        MovementProfile profile = ProfileOf(Level);
        RampPlan plan = Plan(() => planner(room, area, profile));

        FaceTextureWatch textures = Reshape(room, plan.Floor);

        return new RampAnswer(
            slot,
            rectangle,
            plan.Kind,
            Headings.Of(plan.Up),
            plan.Rows,
            plan.RisePerRow,
            plan.Base,
            plan.Top,
            plan.ApproachFloor,
            plan.ExitFloor,
            Finite(plan.LeastClearance),
            plan.Notes,
            MovementLimits.Of(profile),
            FingerprintOf(slot, rectangle),
            textures.FindUntextured(),
            textures.FindResized());
    }

    // The new floors of an area as one geometry step, the step that geometry.flatten makes; the geometry of the room and its neighbors is rebuilt. Answers what tells
    // the faces that are to be textured now.
    private FaceTextureWatch Reshape(Room room, FloorPlan plan)
    {
        var textures = new FaceTextureWatch(Level, room);

        Current.UndoManager.PushGeometryChanged(room);
        plan.ApplyTo(room);
        new RoomRebuild(Current).RebuildArea(room, plan.Area);

        if (plan.AddedFlags != SectorFlags.None)
            Current.RoomSectorPropertiesChange(room);

        return textures;
    }

    private (RectangleInt2 Area, WallFixturePlan? Fixture, uint? OpenerId) PlanOpener(DoorArguments arguments, int openerSlot, Room openerRoom, DoorPlan door, Room doorRoom, TRVersion.Game game)
    {
        bool fixtureGiven = arguments.OpenerX is not null || arguments.OpenerZ is not null || arguments.OpenerWall is not null || arguments.OpenerItemId is not null;

        if (arguments.Opener == DoorOpener.Trigger)
        {
            if (fixtureGiven)
                throw new CommandInvalidArgumentsException("openerX, openerZ, openerWall and openerItemId are for a switch or a key; the opener trigger takes triggerArea.");

            if (arguments.TriggerArea is null && openerRoom != doorRoom)
                throw new CommandInvalidArgumentsException("Pass triggerArea: without it the trigger is on the sector of the door, which is not in the opener room.");

            RectangleInt2 area = arguments.TriggerArea?.ToArea(openerSlot, openerRoom) ?? new RectangleInt2(door.Sector, door.Sector);

            Plan(() => DoorPlanner.RequireFreeTriggerArea(openerRoom, area));

            return (area, null, null);
        }

        if (arguments.Opener is not (DoorOpener.Switch or DoorOpener.Key))
            throw new CommandInvalidArgumentsException($"The opener {arguments.Opener} is not known: pass trigger, switch or key.");

        if (arguments.TriggerArea is not null)
            throw new CommandInvalidArgumentsException("triggerArea is for the opener trigger; a switch or a key hole sets off the trigger on its own sector.");

        if (arguments.OpenerX is not { } x || arguments.OpenerZ is not { } z || arguments.OpenerWall is not { } wall || arguments.OpenerItemId is not { } item)
            throw new CommandInvalidArgumentsException("A switch or a key needs openerX, openerZ, openerWall and openerItemId.");

        VectorInt2 sector = SectorIn(openerSlot, openerRoom, x, z);
        uint id = ItemId(item, "openerItemId");
        bool isSwitch = arguments.Opener == DoorOpener.Switch;
        string role = isSwitch ? "switch" : "key hole";
        RectangleInt2 single = new(sector, sector);

        WallFixturePlan fixture = Plan(() =>
        {
            if (isSwitch)
                DoorPlanner.RequireCategory(game, id, role, PlaceableCategory.Switch);
            else
                DoorPlanner.RequireCategory(game, id, role, PlaceableCategory.KeyHole, PlaceableCategory.PuzzleHole);

            WallFixturePlan planned = DoorPlanner.WallFixture(openerRoom, sector, Headings.ToDirection(wall), "the " + role);

            DoorPlanner.RequireFreeTriggerArea(openerRoom, single);

            return planned;
        });

        if (openerRoom == doorRoom && sector == door.Sector)
            throw new CommandInvalidArgumentsException($"The {role} is on the sector of the door. Put it on another sector, where Lara stands while the door is shut.");

        if (openerRoom == doorRoom && sector == door.BlockedSector)
            throw new CommandInvalidArgumentsException($"The {role} is on the sector that the door blocks, which Lara cannot reach while the door is shut. Put it on another sector.");

        return (single, fixture, id);
    }

    // The triggers of the door: for a switch or a key hole, the trigger of the object itself first (the compiler makes it the setup of the sector, as the editor does
    // when a trigger is added for a switch), then a plain trigger for the door; otherwise one plain trigger for the door.
    private static List<TriggerInstance> Triggers(DoorArguments arguments, RectangleInt2 area, MoveableInstance door, MoveableInstance? opener)
    {
        var triggers = new List<TriggerInstance>();

        if (opener is not null)
        {
            triggers.Add(new TriggerInstance(area)
            {
                TriggerType = arguments.Opener == DoorOpener.Switch ? TriggerType.Switch : TriggerType.Key,
                TargetType = TriggerTargetType.Object,
                Target = opener,
                OneShot = arguments.OneShot
            });
        }

        triggers.Add(new TriggerInstance(area)
        {
            TriggerType = TriggerType.Trigger,
            TargetType = TriggerTargetType.Object,
            Target = door,
            OneShot = arguments.OneShot
        });

        return triggers;
    }

    private (Room Room, RectangleInt2 Area) Area(int slot, SectorRect rectangle)
    {
        Room room = RoomLookup.Get(Level, slot);
        RectangleInt2 area = rectangle.ToArea(slot, room);
        int count = (area.Width + 1) * (area.Height + 1);

        if (count > SectorServices.MaxReadSectors)
            throw new CommandInvalidArgumentsException($"The area is {count} sectors; a block takes at most {SectorServices.MaxReadSectors}. Build it in parts.");

        return (room, area);
    }

    private string FingerprintOf(int slot, SectorRect area)
        => sectors.Get(new GetSectorsArguments(slot, area)).Fingerprint;

    // A room for the commands that join rooms: a flip room is refused, because the portals of its base room reach it by themselves.
    private Room BaseRoom(int slot)
    {
        Room room = RoomLookup.Get(Level, slot);

        if (room.AlternateBaseRoom is { } baseRoom)
            throw new CommandInvalidArgumentsException($"Room {slot} is the flip room of room {RoomLookup.GetSlot(Level, baseRoom)}. Pass the base room: its portals reach the flip room by themselves.");

        return room;
    }

    private static VectorInt2 SectorIn(int slot, Room room, int x, int z)
    {
        if (room.CoordinateInvalid(x, z))
            throw new CommandInvalidArgumentsException($"The sector ({x}, {z}) is not in room {slot}, which has the sectors (0, 0)-({room.NumXSectors - 1}, {room.NumZSectors - 1}).");

        return new VectorInt2(x, z);
    }

    private static uint ItemId(int id, string name)
        => id >= 0 ? (uint)id : throw new CommandInvalidArgumentsException($"{name} is {id}: pass the id of a moveable of the wads (placeables.list lists them).");

    private static void RequirePositive(int value, string name, string unit)
    {
        if (value <= 0)
            throw new CommandInvalidArgumentsException($"{name} is {value}: pass more than 0 ({unit}).");
    }

    private static int? Finite(int clearance)
        => clearance == int.MaxValue ? null : clearance;

    private static PortalDirection WallToward(Direction along) => along switch
    {
        Direction.PositiveX => PortalDirection.WallPositiveX,
        Direction.NegativeX => PortalDirection.WallNegativeX,
        Direction.PositiveZ => PortalDirection.WallPositiveZ,
        _ => PortalDirection.WallNegativeZ
    };

    private static PortalInstance PortalAt(Room room, VectorInt2 sector, PortalDirection direction)
    {
        Sector found = room.Sectors[sector.X, sector.Y];
        PortalInstance? portal = direction switch
        {
            PortalDirection.Floor => found.FloorPortal,
            PortalDirection.Ceiling => found.CeilingPortal,
            _ => found.WallPortal
        };

        return portal ?? throw new InvalidOperationException("The new portal is not where it was made.");
    }

    private PortalEntry PortalEntryOf(ObjectAddressBook book, PortalInstance portal)
    {
        ObjectAddressBook.Entry entry = EntryOf(book, portal);

        return new PortalEntry(entry.Summary, entry.Fingerprint, ObjectDetailsReader.Portal(portal, Level));
    }

    private static ObjectResult ResultOf(ObjectAddressBook book, ObjectInstance instance)
    {
        ObjectAddressBook.Entry entry = EntryOf(book, instance);

        return new ObjectResult(entry.Summary, entry.Fingerprint);
    }

    private static ObjectAddressBook.Entry EntryOf(ObjectAddressBook book, ObjectInstance instance)
        => book.Find(instance) ?? throw new InvalidOperationException("A new object of the block is in no room.");
}
