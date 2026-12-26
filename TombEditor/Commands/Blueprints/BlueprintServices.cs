#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombEditor.Documents;
using TombEditor.Modes;
using TombEditor.Rooms;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Portals;
using TombLib.LevelData.Analysis.TextViews;
using TombLib.LevelData.Blueprints;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;
using TombLib.Wad.Catalog;
using TombLib.Workbench.Settings;

namespace TombEditor.Commands.Blueprints;

/// <summary>
/// Builds rooms from text (<see cref="IBlueprintServices"/>): a thin command over <see cref="RoomBlueprintPlanner"/> and <see cref="RoomBlueprintBuilder"/>, which checks the
/// arguments, finds the rooms that new portals lead to, records the step, rebuilds the rooms and tells the views.
/// </summary>
/// <remarks>
/// <para>
/// <b>One step, all or nothing.</b> The whole build is one structure step of the undo history (<see cref="RoomStructureUndoInstance"/>), which records the room and every room
/// that a new portal could lead to before anything changes. The blueprint is checked whole before the step starts; a new portal that finds no room is refused on the way,
/// and the step then puts the level back as it was.
/// </para>
/// <para>
/// The rooms that a new portal can lead to come from <see cref="PortalCandidates.Find"/> on the level of the session.
/// </para>
/// </remarks>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="document">Announces the changes of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="modes">The mode of the editor, which tells whether a rebuilt room is lit.</param>
/// <param name="settings">Gives the options of the user.</param>
public sealed class BlueprintServices(
    LevelSession session,
    EditorUndoManager history,
    ILevelDocument document,
    ISelectionService selection,
    IModeService modes,
    ISettings settings)
    : IBlueprintServices
{
    /// <inheritdoc />
    public BuildRoomResult Build(BuildRoomArguments arguments)
    {
        Level level = session.Level;
        Room? room = arguments.Room is { } slot ? RoomLookup.Get(level, slot) : null;

        CheckNewRoomArguments(arguments, room);

        RoomBlueprint blueprint = Read(() => RoomBlueprint.Parse(arguments.Blueprint));
        RoomBlueprintPlan plan = Read(() => RoomBlueprintPlanner.Plan(blueprint, room));
        Dictionary<char, Room> chosen = ChosenRooms(arguments, level, plan);

        RequireWholeClicks(arguments, level, room, plan);

        if (plan.IsNew || plan.Resizes)
            CheckSize(level, plan);

        TriangleGuard triangles = TriangleGuard.Of(level, arguments.AllowTriangles);

        triangles.Watch(room is null ? [] : [room]);

        if (room is not null && plan.Sectors.Count == 0 && plan.Portals.Count == 0 && !plan.Resizes)
            return Answer(level, room, plan, blueprint, 0, [], triangles, textures: null);

        // All faces of a new room are to be textured, so only a room that was there is watched.
        FaceTextureWatch? textures = room is null ? null : new FaceTextureWatch(level, room);

        int newSlot = room is null ? FreeSlot(level, arguments.Slot) : -1;
        var target = new RectangleInt2(arguments.X ?? 0, arguments.Z ?? 0, (arguments.X ?? 0) + plan.SizeX - 1, (arguments.Z ?? 0) + plan.SizeZ - 1);
        RectangleInt2 world = room is null ? target : plan.Area + room.SectorPos;

        // The step records the room and, when the blueprint adds portals, every room that one could lead to, so a refusal on the way leaves no trace.
        Room[] recorded = plan.Portals.Count == 0 ? [] : [.. level.ExistingRooms.Where(other => other != room && other.WorldArea.Intersects(world))];

        using var undo = new RoomStructureUndoInstance(history, room is null ? recorded : [room, .. recorded]);

        HashSet<Room> changed;

        if (room is null)
        {
            room = RoomBlueprintBuilder.Create(level, plan, string.IsNullOrWhiteSpace(arguments.Name) ? "Room " + newSlot : arguments.Name);
            room.Position = new VectorInt3(arguments.X ?? 0, arguments.Y ?? 0, arguments.Z ?? 0);
            level.Rooms[newSlot] = room;
            changed = [room];
        }
        else
        {
            changed = [.. RoomBlueprintBuilder.Reshape(level, room, plan)];
        }

        // A refusal leaves the step without a push, which puts the level back.
        triangles.Check(room, plan.Offset);

        var added = new List<(BlueprintPortal Portal, PortalInstance Instance, Room Destination)>();
        var instances = new List<PortalInstance>();

        foreach (BlueprintPortal portal in plan.Portals)
        {
            Room destination = Destination(level, room, portal, chosen);
            IReadOnlyList<PortalInstance> portalInstances = RoomBlueprintBuilder.AddPortal(level, room, portal, destination);

            added.Add((portal, portalInstances[0], destination));
            instances.AddRange(portalInstances);
            changed.UnionWith(portalInstances.Select(static instance => instance.Room));
        }

        Refresh(room, plan, changed, instances);
        undo.Push();
        textures?.Shift(room, plan.Offset);

        return Answer(level, room, plan, blueprint, plan.CountChangedSectors(), added, triangles, textures);
    }

    // Runs the reading or the planning of the blueprint, and gives its refusal the line and the column of the problem.
    private static T Read<T>(Func<T> read)
    {
        try
        {
            return read();
        }
        catch (RoomBlueprintException exception)
        {
            throw new CommandInvalidArgumentsException("The blueprint cannot be built. " + exception.Message, exception);
        }
    }

    private static void CheckNewRoomArguments(BuildRoomArguments arguments, Room? room)
    {
        if (room is null)
            return;

        if (arguments.X is not null || arguments.Y is not null || arguments.Z is not null || arguments.Name is not null || arguments.Slot is not null)
        {
            throw new CommandInvalidArgumentsException(
                "x, y, z, name and slot are for a new room, and room names a room to reshape. Move a room with rooms.move and rename it with rooms.rename.");
        }
    }

    // Checks the y of a new room and the heights that the blueprint changes. A height that the room has already is not a mistake of the blueprint, so it passes.
    private static void RequireWholeClicks(BuildRoomArguments arguments, Level level, Room? room, RoomBlueprintPlan plan)
    {
        WholeClicks.Require(level, arguments.Y ?? 0, "y", arguments.VisualOffset);

        foreach (BlueprintSector change in plan.Sectors)
        {
            (int x, int z) = (change.X - plan.Offset.X, change.Z - plan.Offset.Y);
            Sector? current = room is not null && room.LocalArea.Contains(new VectorInt2(x, z)) ? room.Sectors[x, z] : null;

            Require(change.Floor, current?.Floor, $"The floor of the sector at x {x}, z {z}");
            Require(change.Ceiling, current?.Ceiling, $"The ceiling of the sector at x {x}, z {z}");
        }

        void Require(SectorSurface? planned, SectorSurface? now, string what)
        {
            if (planned is not { } surface)
                return;

            for (SectorEdge corner = 0; corner < SectorEdge.Count; corner++)
            {
                int height = surface.GetHeight(corner);

                if (height != now?.GetHeight(corner))
                    WholeClicks.Require(level, height, what, arguments.VisualOffset);
            }
        }
    }

    private static Dictionary<char, Room> ChosenRooms(BuildRoomArguments arguments, Level level, RoomBlueprintPlan plan)
    {
        var chosen = new Dictionary<char, Room>();

        foreach (BlueprintPortalRoom entry in arguments.PortalRooms ?? [])
        {
            if (entry.Letter.Length != 1 || !plan.Portals.Any(portal => portal.Letter == entry.Letter[0]))
            {
                string letters = plan.Portals.Count == 0 ? "none" : string.Join(", ", plan.Portals.Select(static portal => portal.Letter));

                throw new CommandInvalidArgumentsException($"portalRooms names the letter '{entry.Letter}', which marks no new portal of the blueprint (its new portals: {letters}).");
            }

            if (!chosen.TryAdd(entry.Letter[0], RoomLookup.Get(level, entry.Room)))
                throw new CommandInvalidArgumentsException($"portalRooms names the letter {entry.Letter} twice.");
        }

        return chosen;
    }

    // The engine limit of the size of a room, which the editor warns about when rooms are merged. Only a new or growing room is checked: older levels
    // and merged rooms can be larger already, and a reshape that keeps the size must not be refused for that.
    private static void CheckSize(Level level, RoomBlueprintPlan plan)
    {
        int limit = level.Settings.Engine.LimitOf(Limit.RoomDimensions);

        if (limit > 0 && (plan.SizeX > limit || plan.SizeZ > limit))
        {
            throw new CommandInvalidArgumentsException(
                $"The room would be {plan.SizeX} by {plan.SizeZ} sectors, and a room of {level.Settings.GameVersion} has at most {limit} by {limit} sectors, its border walls included.");
        }
    }

    private static int FreeSlot(Level level, int? requested)
    {
        Room?[] rooms = level.Rooms;

        if (requested is { } slot)
        {
            if (slot < 0 || slot >= rooms.Length)
                throw new CommandInvalidArgumentsException($"Slot {slot} is not a slot of the level. Pass a slot from 0 to {rooms.Length - 1}.");

            return rooms[slot] is null ? slot : throw new CommandInvalidArgumentsException($"Slot {slot} already holds a room.");
        }

        int free = Array.FindIndex(rooms, static other => other is null);

        return free >= 0 ? free : throw new CommandRefusedException(FreeRoomSlots.FullLevelMessage, PopupType.Error);
    }

    // The room on the other side of a new portal: the one room that the editor would connect there, or the one that the arguments chose.
    private static Room Destination(Level level, Room room, BlueprintPortal portal, Dictionary<char, Room> chosen)
    {
        List<Room> candidates = [.. PortalCandidates.Find(level, room, portal.Area)
            .Where(candidate => candidate.Item1 == portal.Direction)
            .Select(static candidate => candidate.Item2)
            .Distinct()];
        string place = $"The new portal {portal.Letter} (line {portal.Line}, column {portal.Column}) in the {Side(portal.Direction)}";

        if (chosen.TryGetValue(portal.Letter, out Room? wanted))
        {
            return candidates.Contains(wanted)
                ? wanted
                : throw new CommandRefusedException($"{place} cannot lead to room {Array.IndexOf(level.Rooms, wanted)}: that room does not meet the sectors of the portal.", PopupType.Error);
        }

        if (candidates.Count == 1)
            return candidates[0];

        if (candidates.Count == 0)
        {
            throw new CommandRefusedException(
                $"{place} leads to no room. The room on the other side must cover the sectors of the portal (a portal in a wall: the border of this room lies in that room; "
                + "in the floor or the ceiling: the room below or above spans them) and meet this room in height. Place or move the rooms first, then write the blueprint again.",
                PopupType.Error);
        }

        string slots = string.Join(", ", candidates.Select(candidate => Array.IndexOf(level.Rooms, candidate)));

        throw new CommandRefusedException($"{place} could lead to rooms {slots}. Name one in portalRooms, with the letter {portal.Letter}.", PopupType.Error);
    }

    private static string Side(PortalDirection direction)
    {
        return direction switch
        {
            PortalDirection.Floor => "floor",
            PortalDirection.Ceiling => "ceiling",
            PortalDirection.WallPositiveZ => "north wall",
            PortalDirection.WallNegativeZ => "south wall",
            PortalDirection.WallPositiveX => "east wall",
            _ => "west wall"
        };
    }

    private void Refresh(Room room, RoomBlueprintPlan plan, HashSet<Room> changed, IReadOnlyList<PortalInstance> portals)
    {
        Parallel.ForEach(changed, other => other.Rebuild(modes.ShouldRelight(), settings.Get(ViewportSettings.HighQualityLightPreview)));

        if (plan.IsNew)
            document.AnnounceRoomListChange();

        // A selection of sectors in a room that grew west or south would point at other sectors, so it moves with them.
        if (plan.Resizes && (selection.Room == room) && selection.Sectors.Valid)
        {
            SectorSelection sectors = selection.Sectors;

            sectors.Region = sectors.Region.Translate(plan.Offset);
            selection.SelectSectors(sectors);
        }

        foreach (Room other in changed)
        {
            document.AnnounceRoomGeometryChange(other);
            document.AnnounceRoomSectorPropertiesChange(other);
        }

        if (plan.Resizes)
            document.AnnounceRoomPropertiesChange(room);

        foreach (PortalInstance portal in portals)
            document.AnnounceObjectChange(portal, ObjectChangeType.Add);
    }

    private static BuildRoomResult Answer(
        Level level,
        Room room,
        RoomBlueprintPlan plan,
        RoomBlueprint blueprint,
        int sectorsChanged,
        IReadOnlyList<(BlueprintPortal Portal, PortalInstance Instance, Room Destination)> added,
        TriangleGuard triangles,
        FaceTextureWatch? textures)
    {
        RoomMapView view = RoomTextMap.Render(room, blueprint.Area + plan.Offset, [RoomMapLayer.Plan, RoomMapLayer.Floor, RoomMapLayer.Ceiling]);

        BlueprintPortalResult[] portals = [.. added.Select(entry => new BlueprintPortalResult(
            entry.Portal.Letter.ToString(),
            RoomTextMap.PortalLetter(room, entry.Instance).ToString(),
            entry.Portal.Direction,
            Array.IndexOf(level.Rooms, entry.Destination),
            SectorRect.From(entry.Portal.Area)))];

        BuildRoomResult result = new(
            RoomLookup.GetSlot(level, room),
            room.Name,
            plan.IsNew,
            plan.Resizes,
            room.NumXSectors,
            room.NumZSectors,
            room.Position.X,
            room.Position.Y,
            room.Position.Z,
            sectorsChanged,
            portals,
            SectorRect.From(view.Area),
            view.Cut,
            RoomTextMap.Reading,
            view.Layers,
            view.Portals,
            string.Empty,
            triangles.Made,
            textures?.FindUntextured(),
            textures?.FindResized());

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }
}
