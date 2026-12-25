#nullable enable

using System.ComponentModel;
using TombEditor.Commands.Spatial;
using TombLib.LevelData;
using TombLib.LevelData.Engines;

namespace TombEditor.Commands.Rules;

/// <summary>What <c>rules.get</c> answers: the movement limits the level is judged by, the measured jumps of Lara, the moves of Lara and the limits of its engine.</summary>
/// <param name="Engine">The game version of the level.</param>
/// <param name="Movement">The movement limits of the level.</param>
/// <param name="MovementIsDefault">Whether the movement limits are the engine defaults.</param>
/// <param name="DefaultMovement">The engine defaults of the movement limits.</param>
/// <param name="HeightGrain">The unit that collision heights are whole multiples of.</param>
/// <param name="DiagonalSteps">The diagonal steps that the collision holds.</param>
/// <param name="Jumps">The measured jumps of Lara.</param>
/// <param name="Moves">The moves that Lara has.</param>
/// <param name="Triangles">Whether agents may make triangles.</param>
/// <param name="Limits">The limits of the engine.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record RulesAnswer(
    [property: Description("The game version that the level is built for, which decides the engine limits and whether Lara crawls.")] TRVersion.Game Engine,
    [property: Description("The movement limits of Lara that the level is judged by: space.sector, space.route, space.jump and the level-building rules follow them. They are a setting of the level, saved with it (rules.set-movement changes them).")] MovementLimits Movement,
    [property: Description("Whether the movement limits are the engine defaults; false when the builder changed them for this level.")] bool MovementIsDefault,
    [property: Description("The engine defaults of the movement limits, for this game version (rules.reset-movement puts them back).")] MovementLimits DefaultMovement,
    [property: Description("The unit, in world units, that every height of a floor, a ceiling and a room must be a multiple of for Lara to collide with it where it is drawn: 256 (whole clicks) in every engine except Tomb Engine, which takes any height (1). The building commands refuse other heights unless visualOffset is given.")] int HeightGrain,
    [property: Description("Which diagonal steps the collision of the engine holds as they are drawn. The editor draws and compiles every step in every game version; a step that the collision does not hold is built with a warning, and Lara stands at another height than the drawn one there (level.check finds them as diagonalSteps).")] EngineDiagonalSteps DiagonalSteps,
    [property: Description("How high and how far Lara jumps, measured from her animations: how low a ceiling may be, how high a ledge and how long a gap at the most. They are the same whatever the movement limits are.")] JumpNumbers Jumps,
    [property: Description("The moves that Lara has in the level.")] EngineMoves Moves,
    [property: Description("Whether you may make triangles: floors and ceilings that are not square, such as diagonal steps, diagonal walls and uneven surfaces.")] TriangleRules Triangles,
    [property: Description("The limits of the engine of the level, as the level compiler checks them.")] EngineLimitsInfo Limits,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>The moves that Lara has in a level.</summary>
/// <param name="Crawl">Whether the level is judged with crawling.</param>
/// <param name="CrawlInEngine">Whether the engine lets Lara crawl.</param>
/// <param name="ClimbableWalls">Whether walls can be made climbable.</param>
/// <param name="MonkeySwing">Whether ceilings can be made monkey swings.</param>
public sealed record EngineMoves(
    [property: Description("Whether the level is judged with Lara crawling, as movement.crawlHeight is: the box \"Lara can crawl\" of the level settings (rules.set-movement crawl). Without it a passage needs the full headroom. It starts on from TR3 on and off for TR1X and TR2X. In TR1X, TR2X and TR3X a player can turn crawling off, unless enforced_config locks enable_crawling in the game flow: tell the user so when a level needs a crawlspace.")] bool Crawl,
    [property: Description("Whether the engine lets Lara crawl at all: not in TR1 and TR2. While this is true and crawl is false, the user can allow it for the level.")] bool CrawlInEngine,
    [property: Description("Whether the editor offers climbable walls (the climbable sector flags) for this game version; TR1 has none.")] bool ClimbableWalls,
    [property: Description("Whether the editor offers monkey swing ceilings (the monkey sector flag) for this game version; the third game added them, and TR1X and TR2X have them too.")] bool MonkeySwing)
{
    /// <summary>Describes the moves of a level.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The moves.</returns>
    internal static EngineMoves Of(LevelSettings settings)
    {
        EngineSpec engine = settings.Engine;

        return new EngineMoves(MovementProfile.Of(settings).CanCrawl, engine.Lara.CanCrawl, engine.Sectors.HasClimbing, engine.Sectors.HasMonkeySwing);
    }
}

/// <summary>Whether agents may make triangles in a level.</summary>
/// <param name="InEngine">Whether the engine has triangles.</param>
/// <param name="OnlySquares">Whether the builder wants only square surfaces.</param>
/// <param name="Allowed">Whether the building commands make triangles without being told to.</param>
public sealed record TriangleRules(
    [property: Description("Whether the collision of the engine has triangles: not in TR1 and TR2, where the game walks on one slope for the whole sector, whatever is drawn.")] bool InEngine,
    [property: Description("Whether the box \"Only square floors and ceilings (no triangles)\" of the level settings is ticked: the builder wants no triangles from you (rules.set-only-squares).")] bool OnlySquares,
    [property: Description("Whether the building commands make triangles. When false they refuse them, except for one call with allowTriangles, which is only for triangles that the user asked for.")] bool Allowed)
{
    /// <summary>Describes the rules of a level.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The rules.</returns>
    internal static TriangleRules Of(LevelSettings settings)
    {
        bool inEngine = settings.Engine.Sectors.HasTriangles;

        return new TriangleRules(inEngine, settings.OnlySquareSurfaces, inEngine && !settings.OnlySquareSurfaces);
    }
}

/// <summary>The diagonal steps that the collision of an engine holds as they are drawn.</summary>
/// <param name="Uneven">Whether a step may be a different height at the two ends of the diagonal.</param>
/// <param name="Crossing">Whether the two halves of a step may cross.</param>
public sealed record EngineDiagonalSteps(
    [property: Description("Whether a step may be a different height at the two ends of the diagonal, for example a flat half beside a half that slopes along the diagonal.")] bool Uneven,
    [property: Description("Whether the two halves of a step may cross: one half is the higher one at one end of the diagonal and the other half at the other end. In Tomb Engine the heights are right, but it can miss that a floor is a step when the halves cross exactly in the middle of the diagonal; notes and the check diagonalSteps say so.")] bool Crossing)
{
    /// <summary>Describes the diagonal steps of an engine.</summary>
    /// <param name="rules">The rules of its sectors.</param>
    /// <returns>The description.</returns>
    internal static EngineDiagonalSteps Of(SectorRules rules)
        => new(rules.HasUnevenDiagonalSteps, rules.HasCrossingDiagonalSteps);
}

/// <summary>The limits of the engine of a level, as the level compiler checks them; a limit is <see langword="null"/> when the engine has none.</summary>
/// <param name="RoomSize">The most sectors of a side of a room.</param>
/// <param name="RoomCount">The most rooms.</param>
/// <param name="VerticalRoomCount">The rooms that vertical portals reach.</param>
/// <param name="MoveableCount">The most moveables.</param>
/// <param name="MoveableSafeCount">The most moveables for saved games.</param>
/// <param name="RoomLightCount">The most dynamic lights of a room.</param>
/// <param name="RoomVertexCount">The most vertices of a room.</param>
/// <param name="RoomFaceCount">About the most faces of a room.</param>
/// <param name="FloorHeight">How far floors and ceilings reach from the world origin.</param>
/// <param name="BoxCount">The most pathfinding boxes.</param>
/// <param name="OverlapCount">The most pathfinding overlaps.</param>
/// <param name="TexturePages">The most texture pages.</param>
/// <param name="TextureInfos">The most texture infos.</param>
public sealed record EngineLimitsInfo(
    [property: Description("The most sectors of each side of a room, with the border walls (32 in the classic engines: 30 inside the walls). The far walls of a larger room turn up on its wrong side in the game, and the compiler warns. Null for no limit.")] int? RoomSize,
    [property: Description("The most rooms a level holds, flip rooms included.")] int? RoomCount,
    [property: Description("How many of the first rooms (by slot, after the compiler's sorting of vertically connected rooms) floor and ceiling portals can lead to; a passable vertical portal to a room further down is dropped. Null for no limit.")] int? VerticalRoomCount,
    [property: Description("The most moveables (enemies, pickups, doors, switches and other items; TR4 and later count AI objects apart) before the game may crash. Null for no limit.")] int? MoveableCount,
    [property: Description("The most moveables before saved games may break. Null for no limit.")] int? MoveableSafeCount,
    [property: Description("The most dynamic lights in one room before the game may crash. Null for no limit.")] int? RoomLightCount,
    [property: Description("The most vertices of the geometry of one room. Null for no limit.")] int? RoomVertexCount,
    [property: Description("About the most faces of the geometry of one room. Null for no limit.")] int? RoomFaceCount,
    [property: Description("How far floors and ceilings may be from the world origin, up or down, in clicks of 256 world units; the classic compilers clamp a sector beyond it. Null for no limit.")] int? FloorHeight,
    [property: Description("The most pathfinding boxes of a level (the enemy navigation areas the compiler builds from the floors). Null for no limit.")] int? BoxCount,
    [property: Description("The most pathfinding overlaps (links between boxes) of a level. Null for no limit.")] int? OverlapCount,
    [property: Description("The most texture pages of a level. Null for no limit.")] int? TexturePages,
    [property: Description("The most texture infos (distinct placements of textures on faces) of a level. Null for no limit.")] int? TextureInfos)
{
    /// <summary>Describes the limits of an engine.</summary>
    /// <param name="limits">The limits.</param>
    /// <returns>The description.</returns>
    internal static EngineLimitsInfo Of(EngineLimits limits)
    {
        return new EngineLimitsInfo(
            limits.RoomSize,
            limits.RoomCount,
            limits.VerticalRoomCount,
            limits.MoveableCount,
            limits.MoveableSafeCount,
            limits.RoomLightCount,
            limits.RoomVertexCount,
            limits.RoomFaceCount,
            limits.FloorHeight,
            limits.BoxCount,
            limits.OverlapCount,
            limits.TexturePages,
            limits.TextureInfos);
    }
}
