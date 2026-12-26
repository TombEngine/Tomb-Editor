#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Serialization;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.TextViews;

namespace TombEditor.Commands.Blueprints;

/// <summary>What <c>rooms.build</c> answers: the room, what changed, and the grids of the result.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Name">The name of the room.</param>
/// <param name="Built">Whether a new room was built.</param>
/// <param name="Resized">Whether the room grew.</param>
/// <param name="SizeX">The number of sectors of the room on x.</param>
/// <param name="SizeZ">The number of sectors of the room on z.</param>
/// <param name="X">The x of the room in world sectors.</param>
/// <param name="Y">The y of the room in units.</param>
/// <param name="Z">The z of the room in world sectors.</param>
/// <param name="SectorsChanged">The number of sectors that the build changed, the sectors of new portals included.</param>
/// <param name="NewPortals">The portals that the blueprint added.</param>
/// <param name="Area">The sectors that the grids show.</param>
/// <param name="Cut">Why the grids show less than the blueprint covers, or <see langword="null"/>.</param>
/// <param name="Reading">How to read the grids.</param>
/// <param name="Layers">The plan, floor and ceiling grids of the result.</param>
/// <param name="Portals">The portals of the area, by letter.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
/// <param name="NewTriangles">The floors and ceilings that the build was allowed to make into triangles, or <see langword="null"/>.</param>
/// <param name="UntexturedFaces">The faces that the run left without a texture, or <see langword="null"/> (then left out of the answer) when there are none.</param>
/// <param name="ResizedFaces">The walls that kept their texture and got another size, and the squares that kept the half tile of a triangle, or <see langword="null"/> (then left out of the answer) when there are none.</param>
public sealed record BuildRoomResult(
    [property: Description("The slot of the room that was built or reshaped.")] int Room,
    [property: Description("The name of the room.")] string Name,
    [property: Description("Whether a new room was built; false when a room was reshaped.")] bool Built,
    [property: Description("Whether the room grew to the size of the blueprint.")] bool Resized,
    [property: Description("The number of sectors of the room on x, the border walls included.")] int SizeX,
    [property: Description("The number of sectors of the room on z, the border walls included.")] int SizeZ,
    [property: Description("The x of the room in world sectors.")] int X,
    [property: Description("The y of the room in units (256 per click); the heights of the grids are relative to it.")] int Y,
    [property: Description("The z of the room in world sectors.")] int Z,
    [property: Description("The number of sectors of the room that the build changed: their kind, floor or ceiling, and the sectors of each new portal (a new portal changes its sectors even where the grids look the same). 0 when the blueprint matched the room and added no portal; then, unless resized is true, no undo step was made.")] int SectorsChanged,
    [property: Description("The portals that the blueprint added, with the letter they have now in the grids.")] IReadOnlyList<BlueprintPortalResult> NewPortals,
    [property: Description("The sectors that the grids show: the sectors of the blueprint, in the coordinates of the room after the change (they move when the room grew west or south).")] SectorRect Area,
    [property: Description("Why the grids show less than the blueprint covers (a map draws at most 32 by 32 sectors), with the way to see the rest; null when they show all of it.")] string? Cut,
    [property: Description("How to read the grids: the orientation, the labels and the units.")] string Reading,
    [property: Description("The plan, floor and ceiling grids of the result, in the format of rooms.map, each with its legend; edit them and pass them to rooms.build again to change the room further.")] IReadOnlyList<TextLayer> Layers,
    [property: Description("The portals that cover a sector of the area, by letter: the room each leads to (its slot), its side and its sectors.")] IReadOnlyList<MapPortal> Portals,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint,
    [property: Description(TriangleGuard.ListDescription)] IReadOnlyList<TriangleSector>? NewTriangles = null,
    [property: Description(FaceTextureWatch.UntexturedDescription)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    FacesToTexture? UntexturedFaces = null,
    [property: Description(FaceTextureWatch.ResizedDescription)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    FacesToTexture? ResizedFaces = null);

/// <summary>A portal that a blueprint added.</summary>
/// <param name="BlueprintLetter">The letter that marked the portal in the blueprint.</param>
/// <param name="Letter">The letter of the portal in the grids now.</param>
/// <param name="Direction">The side of the room that the portal is on.</param>
/// <param name="Destination">The slot of the room that the portal leads to.</param>
/// <param name="Area">The sectors of the portal.</param>
public sealed record BlueprintPortalResult(
    [property: Description("The letter that marked the portal in the blueprint.")] string BlueprintLetter,
    [property: Description("The letter of the portal in the grids of the answer and of rooms.map; the letters of a room follow the side and the place of its portals, so a new portal can take another letter than the blueprint gave it, and move the letters of others.")] string Letter,
    [property: Description("The side of the room that the portal is on: floor, ceiling, or a wall: wallPositiveZ (north), wallNegativeZ (south), wallPositiveX (east) or wallNegativeX (west).")] PortalDirection Direction,
    [property: Description("The slot of the room that the portal leads to.")] int Destination,
    [property: Description("The sectors of the portal, in the coordinates of the room.")] SectorRect Area);
