#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using TombEditor.Commands.Spatial;
using TombEditor.Documents;
using TombEditor.Rooms;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Building;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Commands.Building;

/// <summary>
/// The building blocks that shape the floor of an area: stairs, a slope, a pit and a ledge. They set the floor heights with a geometry undo step (as <c>geometry.flatten</c>), as
/// <see cref="BuildingBlock"/> tells.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="document">Announces the changes of the level.</param>
/// <param name="rebuild">Rebuilds the geometry of rooms.</param>
/// <param name="sectors">Reads the sectors back, for the fingerprint of an area that a block reshaped.</param>
public sealed class FloorBuilding(
    LevelSession session,
    EditorUndoManager history,
    ILevelDocument document,
    RoomRebuild rebuild,
    AgentSectorServices sectors)
{
    private Level Level
        => session.Level;

    /// <summary>Makes stairs.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The stairs.</returns>
    public RampAnswer Stairs(StairsArguments arguments)
    {
        BuildingBlock.RequirePositive(arguments.Rise, "rise", "world units; to go down, turn the direction around");

        return Ramp(arguments.Room, arguments.Area, (room, area, profile) => RampPlanner.Stairs(room, area, Headings.ToDirection(arguments.Up), arguments.Rise, arguments.Base, profile, Grain));
    }

    /// <summary>Makes a slope.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The slope.</returns>
    public RampAnswer Slope(SlopeArguments arguments)
    {
        BuildingBlock.RequirePositive(arguments.Rise, "rise", "world units; to go down, turn the direction around");

        return Ramp(arguments.Room, arguments.Area, (room, area, profile) => RampPlanner.Slope(room, area, Headings.ToDirection(arguments.Up), arguments.Rise, arguments.Slide, arguments.Base, profile, Grain));
    }

    /// <summary>Sinks an area into a pit.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The pit.</returns>
    public PitAnswer Pit(PitArguments arguments)
    {
        BuildingBlock.RequirePositive(arguments.Depth, "depth", "world units");

        (Room room, RectangleInt2 area) = Area(arguments.Room, arguments.Area);
        MovementProfile profile = BuildingBlock.ProfileOf(Level);
        PitPlan plan = BuildingBlock.Plan(() => HeightBlockPlanner.Pit(room, area, arguments.Depth, arguments.Deadly, arguments.Escapable, profile, Grain));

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

    /// <summary>Raises an area into a ledge.</summary>
    /// <param name="arguments">The arguments.</param>
    /// <returns>The ledge.</returns>
    public LedgeAnswer Ledge(LedgeArguments arguments)
    {
        BuildingBlock.RequirePositive(arguments.Height, "height", "world units");

        (Room room, RectangleInt2 area) = Area(arguments.Room, arguments.Area);
        MovementProfile profile = BuildingBlock.ProfileOf(Level);
        LedgePlan plan = BuildingBlock.Plan(() => HeightBlockPlanner.Ledge(room, area, arguments.Height, arguments.Reachable, profile, Grain));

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

    private int Grain
        => Level.Settings.Engine.Sectors.HeightGrain;

    private RampAnswer Ramp(int slot, SectorRect rectangle, Func<Room, RectangleInt2, MovementProfile, RampPlan> planner)
    {
        (Room room, RectangleInt2 area) = Area(slot, rectangle);
        MovementProfile profile = BuildingBlock.ProfileOf(Level);
        RampPlan plan = BuildingBlock.Plan(() => planner(room, area, profile));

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

        history.PushGeometryChanged(room);
        plan.ApplyTo(room);
        rebuild.RebuildArea(room, plan.Area);

        if (plan.AddedFlags != SectorFlags.None)
            document.AnnounceRoomSectorPropertiesChange(room);

        return textures;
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

    private static int? Finite(int clearance)
        => clearance == int.MaxValue ? null : clearance;
}
