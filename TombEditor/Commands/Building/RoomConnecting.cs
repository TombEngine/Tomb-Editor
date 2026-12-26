#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Linq;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Spatial;
using TombEditor.Rooms;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Portals;
using TombLib.LevelData.Building;
using TombLib.LevelData.RoomEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Wad.Catalog;

namespace TombEditor.Commands.Building;

/// <summary>
/// The building blocks that join rooms: the corridor and the portal between rooms that touch. They run <see cref="AdjoiningRooms.Make"/> (<c>rooms.create-adjoining</c>) and
/// <see cref="RoomPortals.Create"/> (<c>geometry.add-portal</c>), as <see cref="BuildingBlock"/> tells.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="adjoiningRooms">Makes rooms next to rooms.</param>
/// <param name="rebuild">Rebuilds the geometry of rooms.</param>
/// <param name="portals">Makes the portals.</param>
/// <param name="rooms">Reads a room back, for the corridor room.</param>
public sealed class RoomConnecting(
    LevelSession session,
    EditorUndoManager history,
    AdjoiningRooms adjoiningRooms,
    RoomRebuild rebuild,
    RoomPortals portals,
    RoomPropertyServices rooms)
{
    private Level Level
        => session.Level;

    /// <summary>Carves a corridor room between two rooms that face each other across a gap.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The corridor and its portals.</returns>
    public CorridorAnswer Corridor(CorridorArguments arguments)
    {
        Room from = BaseRoom(arguments.From);
        Room to = BaseRoom(arguments.To);

        if (from == to)
            throw new CommandInvalidArgumentsException($"Both rooms are room {arguments.From}. Pass two different rooms.");

        BuildingBlock.RequirePositive(arguments.Width, "width", "sectors");
        BuildingBlock.RequirePositive(arguments.Height, "height", "world units");

        MovementProfile profile = BuildingBlock.ProfileOf(Level);
        int maxRoomSectors = Math.Min(Level.Settings.Engine.LimitOf(Limit.RoomDimensions), RoomResize.MaxOversizedDimensions);
        CorridorPlan plan = BuildingBlock.Plan(() => CorridorPlanner.Plan(from, to, arguments.Width, arguments.Height, arguments.Floor, arguments.At, profile, Grain, maxRoomSectors));
        PortalDirection toward = WallToward(plan.Along);

        var textures = new FaceTextureWatch(Level, from, to);
        Room corridor = adjoiningRooms.Make(from, new SectorSelection { Region = plan.FromStrip }, toward, grid: false, plan.Length, select: false);

        if (corridor.SectorPos != plan.SectorPosition || corridor.NumXSectors != plan.SizeX || corridor.NumZSectors != plan.SizeZ)
            throw new InvalidOperationException("The corridor room was not made where the plan put it.");

        history.PushGeometryChanged(corridor);
        plan.ShapeCorridor(corridor);
        rebuild.RebuildArea(corridor, corridor.LocalArea);
        portals.Create(corridor, plan.FarStrip, toward, to, resetSelection: false);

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

    /// <summary>Joins two rooms that touch with a portal.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The portal on both sides.</returns>
    public ConnectRoomsAnswer ConnectRooms(ConnectRoomsArguments arguments)
    {
        Room from = BaseRoom(arguments.From);
        Room to = BaseRoom(arguments.To);

        if (from == to)
            throw new CommandInvalidArgumentsException($"Both rooms are room {arguments.From}. Pass two different rooms.");

        RectangleInt2? limit = arguments.Area?.ToArea(arguments.From, from);
        MovementProfile profile = BuildingBlock.ProfileOf(Level);
        ContactPlan plan = BuildingBlock.Plan(() => ContactPlanner.Plan(from, to, limit, profile));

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

        portals.Create(from, plan.Area, plan.Direction, to, resetSelection: false);

        PortalInstance portal = PortalAt(from, plan.Area.Start, plan.Direction);
        PortalInstance opposite = portal.FindOppositePortal(from) ?? throw new InvalidOperationException("The new portal has no other side.");
        var book = new ObjectAddressBook(Level);

        return new ConnectRoomsAnswer(PortalEntryOf(book, portal), PortalEntryOf(book, opposite), plan.OpeningLowest, plan.OpeningHighest, plan.Notes, MovementLimits.Of(profile), textures.FindUntextured(), textures.FindResized());
    }

    private int Grain
        => Level.Settings.Engine.Sectors.HeightGrain;

    // A room for the commands that join rooms: a flip room is refused, because the portals of its base room reach it by themselves.
    private Room BaseRoom(int slot)
    {
        Room room = RoomLookup.Get(Level, slot);

        if (room.AlternateBaseRoom is { } baseRoom)
            throw new CommandInvalidArgumentsException($"Room {slot} is the flip room of room {RoomLookup.GetSlot(Level, baseRoom)}. Pass the base room: its portals reach the flip room by themselves.");

        return room;
    }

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
        ObjectAddressBook.Entry entry = BuildingBlock.EntryOf(book, portal);

        return new PortalEntry(entry.Summary, entry.Fingerprint, ObjectDetailsReader.Portal(portal, Level));
    }
}
