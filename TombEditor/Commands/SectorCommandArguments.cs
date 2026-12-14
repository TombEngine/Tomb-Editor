#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;

namespace TombEditor.Commands;

/// <summary>The floor or the ceiling of a sector.</summary>
public enum SectorLayer
{
    /// <summary>The floor.</summary>
    Floor,

    /// <summary>The ceiling.</summary>
    Ceiling
}

/// <summary>The direction of a vertical change.</summary>
public enum VerticalDirection
{
    /// <summary>Up.</summary>
    Up,

    /// <summary>Down.</summary>
    Down
}

/// <summary>What a sector is set to.</summary>
public enum SectorKind
{
    /// <summary>A floor sector; its floor has no diagonal step.</summary>
    Floor,

    /// <summary>A floor sector; its ceiling has no diagonal step.</summary>
    Ceiling,

    /// <summary>A wall.</summary>
    Wall
}

/// <summary>The diagonal step that a command sets or rotates.</summary>
public enum DiagonalTarget
{
    /// <summary>The diagonal step of the floor.</summary>
    FloorStep,

    /// <summary>The diagonal step of the ceiling.</summary>
    CeilingStep,

    /// <summary>The diagonal wall.</summary>
    Wall
}

/// <summary>A flag of a sector. <c>sectors.set-flag</c> toggles all of them except the two death flags that only a loaded level can hold; <c>sectors.get</c> reports all of them.</summary>
public enum SectorFlag
{
    /// <summary>The box flag.</summary>
    Box,

    /// <summary>The death flag.</summary>
    Death,

    /// <summary>The monkeyswing flag.</summary>
    Monkeyswing,

    /// <summary>Climbing on the north side (positive Z) of the sector.</summary>
    ClimbNorth,

    /// <summary>Climbing on the east side (positive X) of the sector.</summary>
    ClimbEast,

    /// <summary>Climbing on the south side (negative Z) of the sector.</summary>
    ClimbSouth,

    /// <summary>Climbing on the west side (negative X) of the sector.</summary>
    ClimbWest,

    /// <summary>The floor cannot be walked on.</summary>
    NotWalkable,

    /// <summary>The beetle checkpoint, or the minecart right (TR3 and later).</summary>
    Beetle,

    /// <summary>The trigger triggerer, or the minecart left (TR3 and later).</summary>
    TriggerTriggerer,

    /// <summary>The lava death flag. A loaded level can hold it; the editor has no command that sets it, so <c>sectors.set-flag</c> refuses it.</summary>
    DeathLava,

    /// <summary>The electricity death flag. A loaded level can hold it; the editor has no command that sets it, so <c>sectors.set-flag</c> refuses it.</summary>
    DeathElectricity
}

/// <summary>What a command of the sector group answers: the room and the rectangle that it was addressed to.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The rectangle that was addressed. A run can change more than it: see the remarks of <see cref="ISectorServices"/>.</param>
public sealed record SectorEditResult(int Room, SectorRect Area);

/// <summary>The arguments of <c>geometry.raise</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Amount">The height to add, in units; negative lowers; zero is refused. A click of the editor is the step height of the level (256 for a full click).</param>
/// <param name="Part">The surface to change: <c>qa</c> is the floor, <c>ws</c> the ceiling, and <c>floor2</c>, <c>ceiling2</c> and so on the splits.</param>
/// <param name="Smooth">Whether to smooth the edges of the area into the sectors around it.</param>
/// <param name="OppositeDiagonal">Whether to raise the opposite corner of a diagonal step.</param>
/// <param name="Arrow">The edge or the corner of the area to change, or <c>entireFace</c> for all of it.</param>
public sealed record RaiseArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room.")] SectorRect Area,
    [property: Description("The height to add, in units; negative lowers; zero is refused.")] int Amount,
    [property: Description("The surface to change: qa is the floor, ws the ceiling, floor2, ceiling2 and so on the splits.")] SectorVerticalPart Part = SectorVerticalPart.QA,
    [property: Description("Whether to smooth the edges of the area into the sectors around it, which can change the adjoining rooms.")] bool Smooth = false,
    [property: Description("Whether to raise the opposite corner of a diagonal step.")] bool OppositeDiagonal = false,
    [property: Description("The edge or the corner of the area to change, or entireFace for all of it.")] ArrowType Arrow = ArrowType.EntireFace);

/// <summary>The arguments of <c>geometry.randomize</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Surface">The surface to change.</param>
/// <param name="Direction">Whether the heights move up or down.</param>
/// <param name="Sharp">Whether every corner moves on its own (sharp) or the corners move together (smooth).</param>
/// <param name="Seed">The seed of the random numbers, or <see langword="null"/> for a different result every time.</param>
/// <param name="StepHeight">The size of one random step in units, or <see langword="null"/> for 256 (one click). The commands of the user pass the step height of the toolbar.</param>
public sealed record RandomizeArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room.")] SectorRect Area,
    [property: Description("The surface to change: floor or ceiling.")] SectorLayer Surface,
    [property: Description("Whether the heights move up or down.")] VerticalDirection Direction,
    [property: Description("Whether every corner moves on its own (sharp) or the corners move together (smooth).")] bool Sharp = false,
    [property: Description("The seed of the random numbers; without it the result is different every time and cannot be repeated.")] int? Seed = null,
    [property: Description("The size of one random step in units; without it 256 (one click).")] int? StepHeight = null);

/// <summary>The arguments of the commands that change a surface of an area with a step height: <c>geometry.realign</c>, <c>geometry.convert-to-quads</c>, <c>geometry.smooth</c> and <c>geometry.average</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Surface">The surface to change.</param>
/// <param name="StepHeight">The step height in units, or <see langword="null"/> for 256 (one click). The commands of the user pass the step height of the toolbar.</param>
public sealed record SurfaceStepArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room.")] SectorRect Area,
    [property: Description("The surface to change: floor or ceiling.")] SectorLayer Surface,
    [property: Description("The step height in units; without it 256 (one click).")] int? StepHeight = null);

/// <summary>The arguments of <c>geometry.flip-split</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Surface">The surface whose split direction is flipped.</param>
public sealed record FlipSplitArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room.")] SectorRect Area,
    [property: Description("The surface whose split direction is flipped: floor or ceiling.")] SectorLayer Surface);

/// <summary>The arguments of <c>geometry.grid-walls</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="FiveDivisions">Whether to divide the walls in five instead of three.</param>
/// <param name="Squares">Whether to grid the walls in squares.</param>
public sealed record GridWallsArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room.")] SectorRect Area,
    [property: Description("Whether to divide the walls in five instead of three.")] bool FiveDivisions = false,
    [property: Description("Whether to grid the walls in squares.")] bool Squares = false);

/// <summary>The arguments of <c>geometry.flatten</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Surface">The surface to flatten.</param>
/// <param name="Area">The sectors to change, or <see langword="null"/> for the room without its border.</param>
public sealed record FlattenArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The surface to change: floor or ceiling.")] SectorLayer Surface,
    [property: Description("The sectors to change; without it the room without its border sectors.")] SectorRect? Area = null);

/// <summary>The arguments of <c>geometry.reset</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, or <see langword="null"/> for the room without its border.</param>
public sealed record ResetGeometryArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change; without it the room without its border sectors.")] SectorRect? Area = null);

/// <summary>The arguments of <c>geometry.add-portal</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors that the portal covers, in the coordinates of the room.</param>
/// <param name="Destination">The slot of the room that the portal leads to, or <see langword="null"/> when only one room can be connected.</param>
public sealed record AddPortalArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors that the portal covers, in the coordinates of the room.")] SectorRect Area,
    [property: Description("The slot of the room that the portal leads to; needed when more than one room can be connected.")] int? Destination = null);

/// <summary>The arguments of <c>sectors.set-kind</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Kind">What the sectors are set to.</param>
public sealed record SetSectorKindArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room.")] SectorRect Area,
    [property: Description("What the sectors are set to: floor, ceiling or wall.")] SectorKind Kind);

/// <summary>The arguments of <c>sectors.set-flag</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Flag">The flag to toggle.</param>
public sealed record SetSectorFlagArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room.")] SectorRect Area,
    [property: Description("The flag to toggle: box, death, monkeyswing, climbNorth, climbEast, climbSouth, climbWest, notWalkable, beetle or triggerTriggerer (deathLava and deathElectricity are only read by sectors.get, and refused here). Beetle and triggerTriggerer need TR3 or later, monkeyswing needs TR3 or later, climbing is not in TR1.")] SectorFlag Flag);

/// <summary>The arguments of <c>sectors.set-diagonal</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Target">The diagonal step to set or to rotate.</param>
public sealed record SetDiagonalArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room.")] SectorRect Area,
    [property: Description("The diagonal step to set or rotate: floorStep, ceilingStep or wall.")] DiagonalTarget Target);

/// <summary>The arguments of <c>sectors.toggle-force-floor-solid</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
public sealed record SectorAreaArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room.")] SectorRect Area);

/// <summary>The arguments of <c>sectors.get</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to read, in the coordinates of the room. At most 32 by 32 sectors.</param>
public sealed record GetSectorsArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to read, in the coordinates of the room. At most 32 by 32 sectors; ask for several areas to read more.")] SectorRect Area);

/// <summary>The heights of the four corners of a surface of a sector, in units.</summary>
/// <param name="XnZn">The corner of the lower X and the lower Z.</param>
/// <param name="XpZn">The corner of the higher X and the lower Z.</param>
/// <param name="XpZp">The corner of the higher X and the higher Z.</param>
/// <param name="XnZp">The corner of the lower X and the higher Z.</param>
/// <param name="Split">The diagonal step of the surface: which corner the diagonal cuts off, or none.</param>
public sealed record SurfaceHeights(
    [property: Description("The height of the corner of the lower X and the lower Z, in units (256 per click), relative to the y of the room.")] int XnZn,
    [property: Description("The height of the corner of the higher X and the lower Z, in units.")] int XpZn,
    [property: Description("The height of the corner of the higher X and the higher Z, in units.")] int XpZp,
    [property: Description("The height of the corner of the lower X and the higher Z, in units.")] int XnZp,
    [property: Description("The diagonal step of the surface: which corner the diagonal cuts off (xnZp, xpZp, xpZn or xnZn), or none.")] DiagonalSplit Split);

/// <summary>A sector as <c>sectors.get</c> answers it.</summary>
/// <param name="X">The column of the sector in the room.</param>
/// <param name="Z">The row of the sector in the room.</param>
/// <param name="Kind">What the sector is: floor, wall or borderWall (the walls around the room).</param>
/// <param name="Floor">The floor, with its diagonal split.</param>
/// <param name="Ceiling">The ceiling, with its diagonal split.</param>
/// <param name="ExtraFloorSplits">The number of extra floor splits of the sector (their heights are not listed).</param>
/// <param name="ExtraCeilingSplits">The number of extra ceiling splits of the sector (their heights are not listed).</param>
/// <param name="Flags">The flags that are on: the flags that <c>sectors.set-flag</c> toggles, and the two death flags that a loaded level can hold.</param>
/// <param name="ForceFloorSolid">Whether the floor is forced solid, which <c>sectors.toggle-force-floor-solid</c> toggles.</param>
public sealed record SectorInfo(
    [property: Description("The column of the sector in the room.")] int X,
    [property: Description("The row of the sector in the room.")] int Z,
    [property: Description("What the sector is: floor, wall, or borderWall (the walls around the room).")] SectorType Kind,
    [property: Description("The floor.")] SurfaceHeights Floor,
    [property: Description("The ceiling.")] SurfaceHeights Ceiling,
    [property: Description("The number of extra floor splits of the sector; their heights are not listed.")] int ExtraFloorSplits,
    [property: Description("The number of extra ceiling splits of the sector; their heights are not listed.")] int ExtraCeilingSplits,
    [property: Description("The flags that are on: the flags that sectors.set-flag toggles, and the two death flags deathLava and deathElectricity that a loaded level can hold.")] IReadOnlyList<SectorFlag> Flags,
    [property: Description("Whether the floor is forced solid, which sectors.toggle-force-floor-solid toggles.")] bool ForceFloorSolid);

/// <summary>What <c>sectors.get</c> answers: the room, the rectangle that was read, and its sectors by column, then by row.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The rectangle that was read.</param>
/// <param name="Sectors">The sectors, with the column first: for each X from the lowest, each Z from the lowest.</param>
public sealed record SectorsResult(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The rectangle that was read.")] SectorRect Area,
    [property: Description("The sectors by x, then z: for each column from the lowest x, each row from the lowest z.")] IReadOnlyList<SectorInfo> Sectors);
