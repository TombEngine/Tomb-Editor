#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Serialization;
using TombEditor.Commands.Texturing;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;
using TombLib.Utils;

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
    /// <summary>A floor sector; its floor has no diagonal step, and a diagonal wall is gone from its ceiling too.</summary>
    Floor,

    /// <summary>A floor sector; its ceiling has no diagonal step, and a diagonal wall is gone from its floor too.</summary>
    Ceiling,

    /// <summary>A wall.</summary>
    Wall
}

/// <summary>The diagonal along which a surface of a sector is cut into its two triangles.</summary>
public enum SurfaceDiagonal
{
    /// <summary>From the corner of the lower X and the lower Z to the corner of the higher X and the higher Z.</summary>
    XnZnToXpZp,

    /// <summary>From the corner of the higher X and the lower Z to the corner of the lower X and the higher Z.</summary>
    XpZnToXnZp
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

/// <summary>What a command of the sector group answers: the room and the sectors that it was addressed to.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The rectangle that was addressed, or the bounds of the cells. A run can change more than it: see the remarks of <see cref="ISectorServices"/>.</param>
/// <param name="Cells">The cells as they were given, when they are not every sector of the area; <see langword="null"/> for every sector of the area.</param>
/// <param name="Halves">
/// The sectors of which <c>geometry.raise</c> moved one diagonal half, as they were given, or whose step half <c>geometry.detach-halves</c> detached or <c>geometry.join-halves</c> joined;
/// <see langword="null"/> when every sector moved whole.
/// </param>
/// <param name="Notes">The diagonal steps of the area that the collision of the engine does not hold as they are drawn, or <see langword="null"/> (then left out of the answer) when there are none.</param>
/// <param name="NewTriangles">The floors and ceilings that the run was allowed to make into triangles, or <see langword="null"/>.</param>
/// <param name="AlsoMoved">The sectors beyond the addressed ones that <c>geometry.raise</c> or <c>geometry.smooth</c> moved, or <see langword="null"/> (then left out of the answer) when there are none.</param>
/// <param name="SectorsChanged">The number of addressed sectors whose shape changed, or <see langword="null"/> (then left out of the answer) for the commands that set a flag or a portal.</param>
/// <param name="UntexturedFaces">The faces that the run left without a texture, or <see langword="null"/> (then left out of the answer) when there are none.</param>
/// <param name="ResizedFaces">The walls that kept their texture and got another size, and the squares that kept the half tile of a triangle, or <see langword="null"/> (then left out of the answer) when there are none.</param>
public sealed record SectorEditResult(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The rectangle that was addressed, or the bounds of the cells, in the coordinates of the room. A run can change more than it, for example the corners that it shares with the sectors around it.")] SectorRect Area,
    [property: Description("The cells as they were given, when they are not every sector of the area; null for every sector of the area.")] IReadOnlyList<SectorRect>? Cells = null,
    [property: Description("The sectors of which only one diagonal half moved, as the halves of geometry.raise gave them; for geometry.detach-halves and geometry.join-halves the step half of each sector that changed, by its corner (the corners of the other sectors of the area stay as they were). Null when every sector moved whole, and for every other command.")] IReadOnlyList<SectorHalfArgument>? Halves = null,
    [property: Description("What to know about the result: for geometry.raise without smooth the sectors that did not move, or moved by less than the amount, with what is in the way, and the wall sectors of the area in the opening of a portal, which move the room behind it, and the diagonal steps of the area that the collision of the engine does not hold as they are drawn (rules.get diagonalSteps). Left out when there is nothing to know.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? Notes = null,
    [property: Description(TriangleGuard.ListDescription)] IReadOnlyList<TriangleSector>? NewTriangles = null,
    [property: Description("For geometry.raise and geometry.smooth: the sectors beyond the addressed ones that moved too, by room: the floor and the ceiling behind the opening of a portal when a wall sector in the opening was addressed, and the sectors whose corners smoothing takes along, also in other rooms. Left out when no other sector moved.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<MovedSectors>? AlsoMoved = null,
    [property: Description("How many of the addressed sectors have another shape now (kind, heights or splits); 0 when the run left all of them as they were. Left out for sectors.set-flag and geometry.add-portal.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    int? SectorsChanged = null,
    [property: Description(FaceTextureWatch.UntexturedDescription)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    FacesToTexture? UntexturedFaces = null,
    [property: Description(FaceTextureWatch.ResizedDescription)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    FacesToTexture? ResizedFaces = null);

/// <summary>A floor or a ceiling that is not square.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The x of the sector.</param>
/// <param name="Z">The z of the sector.</param>
/// <param name="Surface">The floor or the ceiling.</param>
public sealed record TriangleSector(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The x of the sector, in the coordinates of the room after the change.")] int X,
    [property: Description("The z of the sector, in the coordinates of the room after the change.")] int Z,
    [property: Description("Whether it is the floor or the ceiling.")] SectorLayer Surface);

/// <summary>The arguments of <c>geometry.raise</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Amount">The height to add, in units; negative lowers; zero is refused. A click of the editor is the step height of the level (256 for a full click).</param>
/// <param name="Part">The surface to change: <c>qa</c> is the floor, <c>ws</c> the ceiling, and <c>floor2</c>, <c>ceiling2</c> and so on the splits.</param>
/// <param name="Smooth">Whether to smooth the edges of the area into the sectors around it. With cells that do not fill the area, the corners of the sectors around the cells that the cells touch move with them.</param>
/// <param name="OppositeDiagonal">Whether to move the other diagonal half: the step half of a split sector held whole, or the half across the diagonal from a half named in the halves.</param>
/// <param name="Arrow">The edge, the corner or the diagonal of the area to change, or <c>entireFace</c> for all of it. On a split surface it moves only the corners of the moving half that it names. Not used by a smooth edit of cells that do not fill the area: every cell moves whole.</param>
/// <param name="Cells">The sectors to change when they are not every sector of the area, as rectangles that may overlap, or <see langword="null"/> for every sector of the area. The area is their bounds.</param>
/// <param name="Halves">The sectors of which only one diagonal half moves, or <see langword="null"/> when every sector moves whole. Only with the floor or the ceiling and no smoothing.</param>
/// <param name="VisualOffset">Whether a height that is not whole clicks is wanted for its looks in an engine that collides at whole clicks.</param>
/// <param name="AllowTriangles">Whether this run may make floors and ceilings that are not square in a level that is without them.</param>
public sealed record RaiseArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room; with cells, the bounds of the cells.")] SectorRect Area,
    [property: Description("The height to add, in units; negative lowers; zero is refused.")] int Amount,
    [property: Description("The surface to change: qa is the floor, ws the ceiling, floor2, ceiling2 and so on the splits.")] SectorVerticalPart Part = SectorVerticalPart.QA,
    [property: Description("Whether to smooth the edges of the area into the sectors around it, which can change the adjoining rooms. With cells that do not fill the area, the corners of the sectors around the cells that the cells touch move with the cells.")] bool Smooth = false,
    [property: Description("Whether to move the other diagonal half: the step half of a split floor or ceiling held whole (the keys for the diagonal step), or the half across the diagonal from a half named in halves. A surface with no diagonal split has no step half and does not move.")] bool OppositeDiagonal = false,
    [property: Description("The corners of each sector to change: entireFace for all of it, an edge (edgeN, edgeE, edgeS, edgeW; north is the higher z, east the higher x), a corner (cornerNW, cornerNE, cornerSE, cornerSW) or a diagonal (diagonalNWSE: the corners xnZp and xpZn; diagonalNESW: xpZp and xnZn). On a split floor or ceiling the arrow moves only the corners that the moving half has, so the main half and the step half each move their own copy of a diagonal corner and a half is tilted by moving its corners; a step half that moves by an arrow gets heights of its own, which sectors.get answers as stepHalf, and a half moves past the other half at one of the two diagonal corners but not at both: the halves may cross in the middle of the sector (rules.get diagonalSteps says whether the engine holds that). In an area of several whole sectors the diagonal steps keep their shape: an edge or a diagonal leaves them alone, and a corner moves only the steps whose split names it; name one step, or its halves, to shape it. With smooth a diagonal moves the whole area, and with smooth and cells that do not fill the area the arrow is not used: every cell moves whole.")] ArrowType Arrow = ArrowType.EntireFace,
    [property: Description("The sectors to change when they are not every sector of the area: rectangles in the coordinates of the room, which may overlap, at most 256; the area must be their bounds. Without it every sector of the area.")] IReadOnlyList<SectorRect>? Cells = null,
    [property: Description("The sectors of which only one diagonal half moves, at most 256, each a sector of the area (and of the cells) whose surface has a diagonal split. Only with part qa or ws and smooth false: smoothing moves corners that both halves share. The arrow names the corners of the half that move. A half moves by the rules of a diagonal step: it moves past the other half at one of the two diagonal corners but not at both, so the halves may cross in the middle of the sector. The open half of a diagonal wall never passes the wall. oppositeDiagonal moves the other half instead. Without it every sector moves whole.")] IReadOnlyList<SectorHalfArgument>? Halves = null,
    [property: Description(WholeClicks.OffsetDescription)] bool VisualOffset = false,
    [property: Description(TriangleGuard.AllowDescription)] bool AllowTriangles = false);

/// <summary>One diagonal half of a split floor or ceiling, in the halves of <c>geometry.raise</c>.</summary>
/// <param name="X">The X of the sector in the room.</param>
/// <param name="Z">The Z of the sector in the room.</param>
/// <param name="Corner">The corner of the half at its right angle, away from the diagonal.</param>
public sealed record SectorHalfArgument(
    [property: Description("The X of the sector in the room, in sectors.")] int X,
    [property: Description("The Z of the sector in the room, in sectors.")] int Z,
    [property: Description("The corner of the half at its right angle, away from the diagonal: xnZp, xpZp, xpZn or xnZn (n is the negative side, p the positive side of x and z). The main half of a split surface has the corner that its split names, the step half the opposite corner; the diagonal ends are no half.")] SectorEdge Corner);

/// <summary>The arguments of <c>geometry.detach-halves</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Surface">The surface whose halves are detached.</param>
/// <param name="StepCorner">For the sectors whose surface has no diagonal split: the corner of the triangle that becomes the step half, or <see langword="null"/> for the default.</param>
/// <param name="Cells">The sectors to change when they are not every sector of the area, as rectangles that may overlap, or <see langword="null"/> for every sector of the area. The area is their bounds.</param>
/// <param name="AllowTriangles">Whether this run may make floors and ceilings that are not square in a level that is without them.</param>
public sealed record DetachHalvesArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room; with cells, the bounds of the cells.")] SectorRect Area,
    [property: Description("The surface whose halves are detached: floor or ceiling.")] SectorLayer Surface,
    [property: Description("For a sector whose surface has no diagonal split: the corner of the triangle that becomes the step half, at its right angle (xnZp, xpZp, xpZn or xnZn). The surface is cut along the diagonal it is drawn with, so only the two corners off that diagonal name a triangle; any other corner, or none, takes the triangle whose corner is the lower on a floor and the higher on a ceiling. Not used for a surface that has a split.")] SectorEdge? StepCorner = null,
    [property: Description("The sectors to change when they are not every sector of the area: rectangles in the coordinates of the room, which may overlap, at most 256; the area must be their bounds. Without it every sector of the area.")] IReadOnlyList<SectorRect>? Cells = null,
    [property: Description(TriangleGuard.AllowDescription)] bool AllowTriangles = false);

/// <summary>The arguments of <c>geometry.join-halves</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Surface">The surface whose halves are joined.</param>
/// <param name="Cells">The sectors to change when they are not every sector of the area, as rectangles that may overlap, or <see langword="null"/> for every sector of the area. The area is their bounds.</param>
public sealed record JoinHalvesArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room; with cells, the bounds of the cells.")] SectorRect Area,
    [property: Description("The surface whose halves are joined: floor or ceiling.")] SectorLayer Surface,
    [property: Description("The sectors to change when they are not every sector of the area: rectangles in the coordinates of the room, which may overlap, at most 256; the area must be their bounds. Without it every sector of the area.")] IReadOnlyList<SectorRect>? Cells = null);

/// <summary>The arguments of <c>geometry.randomize</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Surface">The surface to change.</param>
/// <param name="Direction">Whether the heights move up or down.</param>
/// <param name="Sharp">Whether every corner moves on its own (sharp) or the corners move together (smooth).</param>
/// <param name="Seed">The seed of the random numbers, or <see langword="null"/> for a different result every time.</param>
/// <param name="StepHeight">The size of one random step in units, or <see langword="null"/> for 256 (one click). The commands of the user pass the step height of the toolbar.</param>
/// <param name="Cells">The sectors to change when they are not every sector of the area, as rectangles that may overlap, or <see langword="null"/> for every sector of the area. The area is their bounds.</param>
/// <param name="VisualOffset">Whether a height that is not whole clicks is wanted for its looks in an engine that collides at whole clicks.</param>
/// <param name="AllowTriangles">Whether this run may make floors and ceilings that are not square in a level that is without them.</param>
public sealed record RandomizeArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room; with cells, the bounds of the cells.")] SectorRect Area,
    [property: Description("The surface to change: floor or ceiling.")] SectorLayer Surface,
    [property: Description("Whether the heights move up or down.")] VerticalDirection Direction,
    [property: Description("Whether every corner moves on its own (sharp) or the corners move together (smooth).")] bool Sharp = false,
    [property: Description("The seed of the random numbers; without it the result is different every time and cannot be repeated.")] int? Seed = null,
    [property: Description("The size of one random step in units; without it 256 (one click).")] int? StepHeight = null,
    [property: Description("The sectors to change when they are not every sector of the area: rectangles in the coordinates of the room, which may overlap, at most 256; the area must be their bounds. Without it every sector of the area.")] IReadOnlyList<SectorRect>? Cells = null,
    [property: Description(WholeClicks.OffsetDescription)] bool VisualOffset = false,
    [property: Description(TriangleGuard.AllowDescription)] bool AllowTriangles = false);

/// <summary>The arguments of the commands that change a surface of an area with a step height: <c>geometry.realign</c>, <c>geometry.convert-to-quads</c>, <c>geometry.smooth</c> and <c>geometry.average</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Surface">The surface to change.</param>
/// <param name="StepHeight">The step height in units, or <see langword="null"/> for 256 (one click). The commands of the user pass the step height of the toolbar.</param>
/// <param name="Cells">The sectors to change when they are not every sector of the area, as rectangles that may overlap, or <see langword="null"/> for every sector of the area. The area is their bounds.</param>
/// <param name="VisualOffset">Whether a height that is not whole clicks is wanted for its looks in an engine that collides at whole clicks.</param>
/// <param name="AllowTriangles">Whether this run may make floors and ceilings that are not square in a level that is without them.</param>
public sealed record SurfaceStepArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room; with cells, the bounds of the cells.")] SectorRect Area,
    [property: Description("The surface to change: floor or ceiling.")] SectorLayer Surface,
    [property: Description("The step height in units; without it 256 (one click).")] int? StepHeight = null,
    [property: Description("The sectors to change when they are not every sector of the area: rectangles in the coordinates of the room, which may overlap, at most 256; the area must be their bounds. Without it every sector of the area.")] IReadOnlyList<SectorRect>? Cells = null,
    [property: Description(WholeClicks.OffsetDescription)] bool VisualOffset = false,
    [property: Description(TriangleGuard.AllowDescription)] bool AllowTriangles = false);

/// <summary>The arguments of <c>geometry.flip-split</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Surface">The surface whose split direction is flipped.</param>
/// <param name="Cells">The sectors to change when they are not every sector of the area, as rectangles that may overlap, or <see langword="null"/> for every sector of the area. The area is their bounds.</param>
public sealed record FlipSplitArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room; with cells, the bounds of the cells.")] SectorRect Area,
    [property: Description("The surface whose split direction is flipped: floor or ceiling.")] SectorLayer Surface,
    [property: Description("The sectors to change when they are not every sector of the area: rectangles in the coordinates of the room, which may overlap, at most 256; the area must be their bounds. Without it every sector of the area.")] IReadOnlyList<SectorRect>? Cells = null);

/// <summary>The arguments of <c>geometry.grid-walls</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="FiveDivisions">Whether to divide the walls in five instead of three.</param>
/// <param name="Squares">Whether to grid the walls in squares.</param>
/// <param name="Cells">The sectors to change when they are not every sector of the area, as rectangles that may overlap, or <see langword="null"/> for every sector of the area. The area is their bounds.</param>
public sealed record GridWallsArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room; with cells, the bounds of the cells.")] SectorRect Area,
    [property: Description("Whether to divide the walls in five instead of three.")] bool FiveDivisions = false,
    [property: Description("Whether to grid the walls in squares.")] bool Squares = false,
    [property: Description("The sectors to change when they are not every sector of the area: rectangles in the coordinates of the room, which may overlap, at most 256; the area must be their bounds. Without it every sector of the area.")] IReadOnlyList<SectorRect>? Cells = null);

/// <summary>The arguments of <c>geometry.flatten</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Surface">The surface to flatten.</param>
/// <param name="Area">The sectors to change, or <see langword="null"/> for the room without its border.</param>
/// <param name="Cells">The sectors to change when they are not every sector of the area, as rectangles that may overlap, or <see langword="null"/> for every sector of the area. The area is their bounds.</param>
public sealed record FlattenArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The surface to change: floor or ceiling.")] SectorLayer Surface,
    [property: Description("The sectors to change; with cells, the bounds of the cells; without it the room without its border sectors.")] SectorRect? Area = null,
    [property: Description("The sectors to change when they are not every sector of the area: rectangles in the coordinates of the room, which may overlap, at most 256; the area must be given and be their bounds. Without it every sector of the area.")] IReadOnlyList<SectorRect>? Cells = null);

/// <summary>The arguments of <c>geometry.reset</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, or <see langword="null"/> for the room without its border.</param>
/// <param name="Cells">The sectors to change when they are not every sector of the area, as rectangles that may overlap, or <see langword="null"/> for every sector of the area. The area is their bounds.</param>
public sealed record ResetGeometryArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change; with cells, the bounds of the cells; without it the room without its border sectors.")] SectorRect? Area = null,
    [property: Description("The sectors to change when they are not every sector of the area: rectangles in the coordinates of the room, which may overlap, at most 256; the area must be given and be their bounds. Without it every sector of the area.")] IReadOnlyList<SectorRect>? Cells = null);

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
/// <param name="Cells">The sectors to change when they are not every sector of the area, as rectangles that may overlap, or <see langword="null"/> for every sector of the area. The area is their bounds.</param>
/// <param name="AllowTriangles">Whether this run may make floors and ceilings that are not square in a level that is without them.</param>
public sealed record SetSectorKindArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room; with cells, the bounds of the cells.")] SectorRect Area,
    [property: Description("What the sectors are set to: floor, ceiling or wall.")] SectorKind Kind,
    [property: Description("The sectors to change when they are not every sector of the area: rectangles in the coordinates of the room, which may overlap, at most 256; the area must be their bounds. Without it every sector of the area.")] IReadOnlyList<SectorRect>? Cells = null,
    [property: Description(TriangleGuard.AllowDescription)] bool AllowTriangles = false);

/// <summary>The arguments of <c>sectors.set-flag</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Flag">The flag.</param>
/// <param name="Cells">The sectors to change when they are not every sector of the area, as rectangles that may overlap, or <see langword="null"/> for every sector of the area. The area is their bounds.</param>
/// <param name="On">Whether the sectors have the flag afterwards, or <see langword="null"/> to toggle it.</param>
public sealed record SetSectorFlagArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room; with cells, the bounds of the cells.")] SectorRect Area,
    [property: Description("The flag to set or toggle: box, death, monkeyswing, climbNorth, climbEast, climbSouth, climbWest, notWalkable, beetle or triggerTriggerer (deathLava and deathElectricity are only read by sectors.get, and refused here). Beetle and triggerTriggerer need TR3 or later, monkeyswing needs TR3 or later, climbing is not in TR1.")] SectorFlag Flag,
    [property: Description("The sectors to change when they are not every sector of the area: rectangles in the coordinates of the room, which may overlap, at most 256; the area must be their bounds. Without it every sector of the area.")] IReadOnlyList<SectorRect>? Cells = null,
    [property: Description("Whether the sectors have the flag afterwards: true sets it, false clears it, on every sector. Without it the flag is toggled.")] bool? On = null);

/// <summary>The arguments of <c>sectors.set-diagonal</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Target">The diagonal step to set or to rotate.</param>
/// <param name="Cells">The sectors to change when they are not every sector of the area, as rectangles that may overlap, or <see langword="null"/> for every sector of the area. The area is their bounds.</param>
/// <param name="AllowTriangles">Whether this run may make floors and ceilings that are not square in a level that is without them.</param>
public sealed record SetDiagonalArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room; with cells, the bounds of the cells.")] SectorRect Area,
    [property: Description("The diagonal step to set or rotate: floorStep, ceilingStep or wall.")] DiagonalTarget Target,
    [property: Description("The sectors to change when they are not every sector of the area: rectangles in the coordinates of the room, which may overlap, at most 256; the area must be their bounds. Without it every sector of the area.")] IReadOnlyList<SectorRect>? Cells = null,
    [property: Description(TriangleGuard.AllowDescription)] bool AllowTriangles = false);

/// <summary>The arguments of <c>sectors.toggle-force-floor-solid</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to change, in the coordinates of the room.</param>
/// <param name="Cells">The sectors to change when they are not every sector of the area, as rectangles that may overlap, or <see langword="null"/> for every sector of the area. The area is their bounds.</param>
public sealed record SectorAreaArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to change, in the coordinates of the room; with cells, the bounds of the cells.")] SectorRect Area,
    [property: Description("The sectors to change when they are not every sector of the area: rectangles in the coordinates of the room, which may overlap, at most 256; the area must be their bounds. Without it every sector of the area.")] IReadOnlyList<SectorRect>? Cells = null);

/// <summary>The arguments of <c>sectors.get</c>.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The sectors to read, in the coordinates of the room. At most <see cref="SectorServices.MaxReadSectors"/> sectors of any shape.</param>
/// <param name="Faces">Whether to answer the texture of each face of each sector.</param>
public sealed record GetSectorsArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The sectors to read, in the coordinates of the room. At most 256 sectors of any shape (16 by 16, or a strip of 256 by 1); ask for several areas to read more.")] SectorRect Area,
    [property: Description("Whether to answer the texture of each textured face of each sector; without it the faces are left out (null), which keeps the answer small.")] bool Faces = false);

/// <summary>The heights of the four corners of a surface of a sector, in units.</summary>
/// <param name="XnZn">The corner of the lower X and the lower Z.</param>
/// <param name="XpZn">The corner of the higher X and the lower Z.</param>
/// <param name="XpZp">The corner of the higher X and the higher Z.</param>
/// <param name="XnZp">The corner of the lower X and the higher Z.</param>
/// <param name="Split">The diagonal step of the surface: which corner the diagonal cuts off, or none.</param>
/// <param name="Diagonal">The diagonal along which the surface is cut into its two triangles.</param>
/// <param name="StepHalf">The heights of a detached step half at its two diagonal corners, or <see langword="null"/> (then left out of the answer) while the step half is flat at its apex.</param>
public sealed record SurfaceHeights(
    [property: Description("The height of the corner of the lower X and the lower Z, in units (256 per click), relative to the y of the room.")] int XnZn,
    [property: Description("The height of the corner of the higher X and the lower Z, in units.")] int XpZn,
    [property: Description("The height of the corner of the higher X and the higher Z, in units.")] int XpZp,
    [property: Description("The height of the corner of the lower X and the higher Z, in units.")] int XnZp,
    [property: Description("The diagonal step of the surface: which corner the diagonal cuts off (xnZp, xpZp, xpZn or xnZn), or none. On a wall sector a split makes it a diagonal wall, whose floor and ceiling are the triangle that is left: the corner opposite the split and the two heights of stepHalf (all three at the height of that corner without a stepHalf). The other corners belong to the wall.")] DiagonalSplit Split,
    [property: Description("The diagonal along which the surface is cut into its two triangles: xnZnToXpZp or xpZnToXnZp. A diagonal step decides it; on a flat or a plain sloped surface it is the direction that geometry.flip-split flips.")] SurfaceDiagonal Diagonal,
    [property: Description("Only for a split surface whose step half is detached: the heights of the step half at its diagonal corner of the lower x and of the higher x, in units relative to the y of the room. The four corners above are the main half (the triangle at the split corner) and the apex, the corner opposite the split, which the step half has alone; the step half is the triangle of the apex and these two heights. Left out while the step half is not detached: it is then flat at the height of the apex. geometry.detach-halves detaches it, a raise with an edge, corner or diagonal arrow and oppositeDiagonal moves its corners, and geometry.join-halves makes it flat again.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    StepHalfHeights? StepHalf = null);

/// <summary>The heights of the four corners of an extra split of a sector, in units.</summary>
/// <param name="XnZn">The corner of the lower X and the lower Z.</param>
/// <param name="XpZn">The corner of the higher X and the lower Z.</param>
/// <param name="XpZp">The corner of the higher X and the higher Z.</param>
/// <param name="XnZp">The corner of the lower X and the higher Z.</param>
public sealed record SplitHeights(
    [property: Description("The height of the corner of the lower X and the lower Z, in units (256 per click), relative to the y of the room.")] int XnZn,
    [property: Description("The height of the corner of the higher X and the lower Z, in units.")] int XpZn,
    [property: Description("The height of the corner of the higher X and the higher Z, in units.")] int XpZp,
    [property: Description("The height of the corner of the lower X and the higher Z, in units.")] int XnZp);

/// <summary>The texture of a face of a sector.</summary>
/// <param name="Face">The face.</param>
/// <param name="Texture">The index of the level texture.</param>
/// <param name="Invisible">Whether the face is invisible.</param>
/// <param name="Area">The rectangle of the texture that the face shows.</param>
/// <param name="BlendMode">The blending mode.</param>
/// <param name="DoubleSided">Whether the face is double-sided.</param>
/// <param name="Drawn">Whether the room draws the face.</param>
/// <param name="QuarterTurns">The quarter turns of the texture, or <see langword="null"/> when no rectangle gives it.</param>
/// <param name="Mirror">Whether the texture is mirrored, or <see langword="null"/> when no rectangle gives it.</param>
/// <param name="UvMode">How the corners of the texture went to the corners of the face, when not fitted.</param>
public sealed record FaceTexture(
    [property: Description("The face: floor and floor_Triangle2 (the two triangles of the floor), ceiling and ceiling_Triangle2, or a wall face named wall_<Side>_<Part>, where the side is PositiveZ (north), NegativeZ (south), PositiveX (east), NegativeX (west) or Diagonal, and the part is QA (the floor step), Floor2 to Floor9 (the extra floor splits), Middle (between the floor and the ceiling), WS (the ceiling step) or Ceiling2 to Ceiling9; for example wall_PositiveX_QA. A diagonal step whose halves cross also has wall_Diagonal_QA_Reverse (floor) or wall_Diagonal_WS_Reverse (ceiling), the wall past the crossing, which faces the other way.")] SectorFace Face,
    [property: Description("The index of the texture in the level textures of textures.list, or null when the face is invisible or shows a texture that is not one of them.")] int? Texture,
    [property: Description("Whether the face is invisible (textured with the invisible texture).")] bool Invisible,
    [property: Description("The rectangle of the texture that the face shows, in pixels (the box around its texture coordinates); null for an invisible face.")] TextureRect? Area,
    [property: Description("The blending mode of the face: normal, alphaTest, additive, subtract and so on.")] BlendMode BlendMode,
    [property: Description("Whether the face is drawn from both sides.")] bool DoubleSided,
    [property: Description("Whether the room draws the face. False: the geometry has no such face now, for example since its step was levelled; the texture is only kept for the day the face comes back, and textures.apply-faces skips the face. False too for floor_Triangle2 and ceiling_Triangle2 where the surface is flat and drawn as one square: the first face shows the whole square, and the second is no bare or wrong face; textures.apply-faces takes it all the same, so that it is textured when a slope or a split brings it out.")] bool Drawn,
    [property: Description("The quarter turns of the texture, from 0 to 3, as textures.apply-faces takes them: that command with this texture, area, blendMode, doubleSided, quarterTurns, mirror and uvMode gives the face the same texture again. Null when no rectangle of a texture gives this one (it was spread over several faces, cut freely, or the face changed its shape since and shows a squeezed texture), and for a face that is invisible or that textures.apply-faces skips; textures.copy-room copies such a texture as it is.")] int? QuarterTurns,
    [property: Description("Whether the texture is mirrored, before the turns, as textures.apply-faces takes it; null when quarterTurns is.")] bool? Mirror,
    [property: Description("raw when the corners of the texture went to the corners of the face as they are; left out for fit, the default of textures.apply-faces.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    TextureUvMode? UvMode = null);

/// <summary>A sector as <c>sectors.get</c> answers it.</summary>
/// <param name="X">The column of the sector in the room.</param>
/// <param name="Z">The row of the sector in the room.</param>
/// <param name="Kind">What the sector is: floor, wall or borderWall (the walls around the room).</param>
/// <param name="Floor">The floor, with its diagonal split.</param>
/// <param name="Ceiling">The ceiling, with its diagonal split.</param>
/// <param name="ExtraFloorSplits">The extra floor splits of the sector, in the order of the parts <c>floor2</c>, <c>floor3</c> and so on.</param>
/// <param name="ExtraCeilingSplits">The extra ceiling splits of the sector, in the order of the parts <c>ceiling2</c>, <c>ceiling3</c> and so on.</param>
/// <param name="Flags">The flags that are on: the flags that <c>sectors.set-flag</c> toggles, and the two death flags that a loaded level can hold.</param>
/// <param name="ForceFloorSolid">Whether the floor is forced solid, which <c>sectors.toggle-force-floor-solid</c> toggles.</param>
/// <param name="Faces">The textured faces, when they were asked for.</param>
/// <param name="FloorTriangles">The two triangles of the floor, or <see langword="null"/> when they are alike.</param>
/// <param name="CeilingTriangles">The two triangles of the ceiling, or <see langword="null"/> when they are alike.</param>
public sealed record SectorInfo(
    [property: Description("The column of the sector in the room.")] int X,
    [property: Description("The row of the sector in the room.")] int Z,
    [property: Description("What the sector is: floor, wall, or borderWall (the walls around the room).")] SectorType Kind,
    [property: Description("The floor.")] SurfaceHeights Floor,
    [property: Description("The ceiling.")] SurfaceHeights Ceiling,
    [property: Description("The extra floor splits of the sector (the parts floor2, floor3 and so on of geometry.raise), in that order; empty when it has none.")] IReadOnlyList<SplitHeights> ExtraFloorSplits,
    [property: Description("The extra ceiling splits of the sector (the parts ceiling2, ceiling3 and so on of geometry.raise), in that order; empty when it has none.")] IReadOnlyList<SplitHeights> ExtraCeilingSplits,
    [property: Description("The flags that are on: the flags that sectors.set-flag toggles, and the two death flags deathLava and deathElectricity that a loaded level can hold.")] IReadOnlyList<SectorFlag> Flags,
    [property: Description("Whether the floor is forced solid, which sectors.toggle-force-floor-solid toggles.")] bool ForceFloorSolid,
    [property: Description("The faces of the sector that have a texture stored, in the order of the face ids; a face without a texture is left out. A face keeps its texture when the geometry stops drawing it (a wall step that was flattened, for example), so a listed face is not always drawn (see its drawn field). Null unless faces was asked for.")] IReadOnlyList<FaceTexture>? Faces,
    [property: Description("Given when the two triangles of the floor are not alike: one opens into the room below and the other is solid (the edge of a pool), one is higher (a triangular step), one is flat and the other a slope, or one is the solid half of a diagonal wall. Each triangle is a face of its own and wants a texture of its own; textures.apply takes one of them with opening or half. Left out when they are alike and for walls.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    SurfaceTriangles? FloorTriangles = null,
    [property: Description("The same for the two triangles of the ceiling.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    SurfaceTriangles? CeilingTriangles = null);

/// <summary>What <c>sectors.get</c> answers: the room, the rectangle that was read, its sectors by column, then by row, and the fingerprint of what was read.</summary>
/// <param name="Room">The slot of the room in the level.</param>
/// <param name="Area">The rectangle that was read.</param>
/// <param name="Sectors">The sectors, with the column first: for each X from the lowest, each Z from the lowest.</param>
/// <param name="Fingerprint">The fingerprint of the sectors that were read.</param>
public sealed record SectorsResult(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The rectangle that was read.")] SectorRect Area,
    [property: Description("The sectors by x, then z: for each column from the lowest x, each row from the lowest z.")] IReadOnlyList<SectorInfo> Sectors,
    [property: Description("The fingerprint of the sectors that were read: the same area read again with the same arguments gives the same fingerprint until a value of the answer changes.")] string Fingerprint);
