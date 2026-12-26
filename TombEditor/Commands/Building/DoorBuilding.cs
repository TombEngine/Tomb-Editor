#nullable enable

using Nickelony.Toolkit.Commands;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Spatial;
using TombEditor.Sessions;
using TombEditor.Triggers;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Placeables;
using TombLib.LevelData.Building;
using TombLib.Wad;

namespace TombEditor.Commands.Building;

/// <summary>
/// The building block that places a door with what opens it. It runs <see cref="ObjectServices.Place"/> (<c>objects.add</c>) and <see cref="TriggerPlacing"/>, as <see cref="BuildingBlock"/> tells.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="objects">Places objects with the checks of the editor, for an agent.</param>
/// <param name="triggerPlacing">Places the triggers.</param>
public sealed class DoorBuilding(LevelSession session, AgentObjectServices objects, TriggerPlacing triggerPlacing)
{
    private Level Level
        => session.Level;

    /// <summary>Places a door with what opens it.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The door, the opener and the triggers.</returns>
    public DoorAnswer Door(DoorArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        VectorInt2 sector = SectorIn(arguments.Room, room, arguments.X, arguments.Z);
        int openerSlot = arguments.OpenerRoom ?? arguments.Room;
        Room openerRoom = RoomLookup.Get(Level, openerSlot);
        TRVersion.Game game = Level.Settings.GameVersion;
        MovementProfile profile = BuildingBlock.ProfileOf(Level);
        uint doorId = ItemId(arguments.ItemId, "itemId");

        DoorPlan door = BuildingBlock.Plan(() =>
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

        triggerPlacing.Place(openerRoom, area, triggers);

        var book = new ObjectAddressBook(Level);

        return new DoorAnswer(
            ResultOf(book, doorInstance),
            openerInstance is null ? null : ResultOf(book, openerInstance),
            [.. triggers.Select(trigger => ObjectDetailsReader.TriggerEntryOf(BuildingBlock.EntryOf(book, trigger), Level, book))],
            door.RotationY,
            new SectorRef(arguments.Room, door.BlockedSector.X, door.BlockedSector.Y),
            door.BlockedIsPortal,
            door.Notes,
            MovementLimits.Of(profile));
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

            BuildingBlock.Plan(() => DoorPlanner.RequireFreeTriggerArea(openerRoom, area));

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

        WallFixturePlan fixture = BuildingBlock.Plan(() =>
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

    private static VectorInt2 SectorIn(int slot, Room room, int x, int z)
    {
        if (room.CoordinateInvalid(x, z))
            throw new CommandInvalidArgumentsException($"The sector ({x}, {z}) is not in room {slot}, which has the sectors (0, 0)-({room.NumXSectors - 1}, {room.NumZSectors - 1}).");

        return new VectorInt2(x, z);
    }

    private static uint ItemId(int id, string name)
        => id >= 0 ? (uint)id : throw new CommandInvalidArgumentsException($"{name} is {id}: pass the id of a moveable of the wads (placeables.list lists them).");

    private static ObjectResult ResultOf(ObjectAddressBook book, ObjectInstance instance)
    {
        ObjectAddressBook.Entry entry = BuildingBlock.EntryOf(book, instance);

        return new ObjectResult(entry.Summary, entry.Fingerprint);
    }
}
