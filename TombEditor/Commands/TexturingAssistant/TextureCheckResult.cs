#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Serialization;
using TombLib.LevelData.Analysis.Texturing;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Commands.TexturingAssistant;

/// <summary>A face of a sector of a room.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The X of the sector.</param>
/// <param name="Z">The Z of the sector.</param>
/// <param name="Face">The face.</param>
public sealed record TextureFaceRef(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The X of the sector, in sectors from the corner of the room.")] int X,
    [property: Description("The Z of the sector, in sectors from the corner of the room.")] int Z,
    [property: Description("The face, with the names that sectors.get and textures.apply-faces use, such as floor, floor_Triangle2 or wall_PositiveX_QA.")] SectorFace Face);

/// <summary>A point of a texture.</summary>
/// <param name="U">The column.</param>
/// <param name="V">The row.</param>
public sealed record TexturePoint(
    [property: Description("The column, in pixels of the texture from its left edge.")] float U,
    [property: Description("The row, in pixels of the texture from its top edge.")] float V);

/// <summary>A texture to apply to one face, as <c>textures.apply-faces</c> takes it.</summary>
/// <param name="Texture">The index of the level texture.</param>
/// <param name="Area">The rectangle of the texture.</param>
/// <param name="QuarterTurns">The quarter turns.</param>
/// <param name="Mirror">Whether to mirror.</param>
public sealed record SuggestedTexture(
    [property: Description("The index of the level texture.")] int Texture,
    [property: Description("The rectangle of the texture, in pixels: pass it as area.")] TextureRect Area,
    [property: Description("Pass it as quarterTurns.")] int QuarterTurns,
    [property: Description("Pass it as mirror.")] bool Mirror);

/// <summary>A change of one face that a finding suggests.</summary>
/// <param name="Mirror">Whether to mirror the texture of the face first.</param>
/// <param name="QuarterTurns">How many times to turn it.</param>
/// <param name="Apply">The same change as a texture for <c>textures.apply-faces</c>.</param>
/// <param name="Corners">The texture coordinates the face would have.</param>
public sealed record TextureFixInfo(
    [property: Description("For a turned texture: whether to mirror the texture the face has now first, as Mirror texture of the editor does; null for a shift.")] bool? Mirror,
    [property: Description("For a turned texture: how many times to turn it after that, each as Rotate texture of the editor does, from 0 to 3; null for a shift.")] int? QuarterTurns,
    [property: Description("The same change as a texture for textures.apply-faces with this face and uvMode raw, when the face is a quad that would show a whole rectangle of a level texture; null otherwise (a triangle, or a shape that no rectangle gives).")] SuggestedTexture? Apply,
    [property: Description("The texture coordinates the face would have, in the order of its texture coordinates (three for a triangle, four for a quad).")] IReadOnlyList<TexturePoint> Corners);

/// <summary>Something the check found.</summary>
/// <param name="Kind">What the finding is about.</param>
/// <param name="Face">The face.</param>
/// <param name="Texture">The level texture of the face.</param>
/// <param name="Area">The rectangle of the texture that the face shows.</param>
/// <param name="Neighbors">The faces across the edges where the texture breaks.</param>
/// <param name="StretchRatio">How stretched the texture is.</param>
/// <param name="PixelsPerSector">The pixels per sector of the face.</param>
/// <param name="TypicalPixelsPerSector">The comparison for the pixels per sector.</param>
/// <param name="Difference">The color jump across the edge now.</param>
/// <param name="DifferenceAfterFix">The color jump with the fix.</param>
/// <param name="TypicalStep">The color step next to the edge.</param>
/// <param name="Fix">The suggested change.</param>
/// <param name="Advice">What to do, in words.</param>
/// <param name="BySlope">Whether a stretched floor or ceiling is stretched by its slope alone; otherwise <see langword="null"/> (then left out of the answer).</param>
public sealed record TextureFindingInfo(
    [property: Description("stretched, scale, turned or misaligned, as the kinds argument describes them.")] TextureFindingKind Kind,
    [property: Description("The face.")] TextureFaceRef Face,
    [property: Description("The index of the level texture that the face shows, as textures.list gives it; -1 for a texture that is not a level texture.")] int Texture,
    [property: Description("The box around the texture coordinates of the face, in pixels of the texture.")] TextureRect Area,
    [property: Description("For turned and misaligned: the faces across the edges where the texture breaks and the fix makes it join; empty for the other kinds.")] IReadOnlyList<TextureFaceRef> Neighbors,
    [property: Description("For stretched: how many times denser the face shows its texture along one direction than along the other; null for the other kinds.")] double? StretchRatio,
    [property: Description("For stretched: the texture pixels that one sector (1024 world units) of the face shows along its densest direction. For scale: the pixels per sector of the face, on average over its directions (64 for a classic tile on one sector). Null for the other kinds.")] double? PixelsPerSector,
    [property: Description("For stretched: the pixels per sector along the sparsest direction. For scale: the middle value of the pixels per sector of the checked faces with the same texture. Null for the other kinds.")] double? TypicalPixelsPerSector,
    [property: Description("For turned and misaligned: the mean color jump across the edge now, from 0 to 255 (the largest over the listed edges); null for the other kinds.")] double? Difference,
    [property: Description("For turned and misaligned: the color jump across that edge with the fix.")] double? DifferenceAfterFix,
    [property: Description("For turned and misaligned: the typical color step from pixel to pixel next to that edge; an edge is seamless when the jump is at most 1.5 times this plus 6.")] double? TypicalStep,
    [property: Description("For turned and misaligned: the change of this face that makes the texture run on; null for stretched and scale, which are fixed by texturing the face again.")] TextureFixInfo? Fix,
    [property: Description("What the finding means and how to fix it, in words. A seam can be meant, so apply a fix only when the texture should run on.")] string Advice,
    [property: Description("True for a stretched floor or ceiling that is stretched by its slope alone: from above it shows its tile evenly, so no other tile area is better, and it is usually fine as it is. These findings come after all others. Left out for the others.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    bool? BySlope = null);

/// <summary>How many findings there are of each kind.</summary>
/// <param name="Stretched">The stretched faces.</param>
/// <param name="Scale">The faces at another scale.</param>
/// <param name="Turned">The turned textures.</param>
/// <param name="Misaligned">The shifted textures.</param>
/// <param name="StretchedBySlope">The stretched faces that only their slope stretches.</param>
public sealed record TextureFindingCounts(
    [property: Description("The number of stretched faces, those of stretchedBySlope included.")] int Stretched,
    [property: Description("The number of faces that show their texture at another scale than most faces with it.")] int Scale,
    [property: Description("The number of faces whose texture runs on when turned or mirrored.")] int Turned,
    [property: Description("The number of faces whose texture runs on when shifted.")] int Misaligned,
    [property: Description("How many of the stretched faces are floors and ceilings that only their slope stretches (bySlope), which are usually fine.")] int StretchedBySlope);

/// <summary>How the shared edges of the checked faces join.</summary>
/// <param name="Count">The compared edges.</param>
/// <param name="Seamless">The edges that join.</param>
/// <param name="Uncompared">The edges with too few opaque pixels.</param>
/// <param name="InherentSeams">The seams of tiles that do not repeat.</param>
/// <param name="OtherSeams">The other seams.</param>
public sealed record TextureEdgeSummary(
    [property: Description("The number of edges where two checked faces meet and a texture could run on: floors with floors, ceilings with ceilings, wall faces of one side next to or above each other, and walls at a corner.")] int Count,
    [property: Description("The edges where the textures join seamlessly.")] int Seamless,
    [property: Description("The edges with too few opaque pixels on one side to compare.")] int Uncompared,
    [property: Description("The edges where both faces show the same rectangle the same way and the tile does not repeat seamlessly in that direction: only another tile hides these seams (textures.tiles tells which tiles repeat).")] int InherentSeams,
    [property: Description("The other edges that break and that no change of one face fixes: usually a seam by design between unrelated pictures, such as a trim next to a wall, or the edge between two runs of faces that show a texture out of step, which only a change of a whole run fixes. They are not findings.")] int OtherSeams);

/// <summary>What <c>textures.check</c> answers.</summary>
/// <param name="Rooms">The slots of the checked rooms.</param>
/// <param name="Faces">The checked faces.</param>
/// <param name="Edges">How the shared edges join, when they were compared.</param>
/// <param name="Counts">The findings of each kind.</param>
/// <param name="Total">The number of findings.</param>
/// <param name="Offset">The number of findings skipped before the answered ones.</param>
/// <param name="Findings">The answered findings.</param>
/// <param name="Remaining">The findings after the answered ones.</param>
/// <param name="Fingerprint">The fingerprint of the face textures of the checked rooms.</param>
public sealed record TextureCheckResult(
    [property: Description("The slots of the rooms that were checked.")] IReadOnlyList<int> Rooms,
    [property: Description("The number of faces that were checked: the faces that show a loaded level texture (untextured and invisible faces are left out).")] int Faces,
    [property: Description("How the edges where the checked faces meet join; null when kinds asks for neither turned nor misaligned, since then no edge is compared.")] TextureEdgeSummary? Edges,
    [property: Description("The number of findings of each kind.")] TextureFindingCounts Counts,
    [property: Description("The number of findings, on every page.")] int Total,
    [property: Description("The number of findings skipped before this page.")] int Offset,
    [property: Description("The findings of this page, at most limit. The check never changes the texturing; apply a fix with textures.apply-faces when the texture should run on.")] IReadOnlyList<TextureFindingInfo> Findings,
    [property: Description("The number of findings after this page; pass offset plus the listed count to read them.")] int Remaining,
    [property: Description("The fingerprint of the textures of the faces of the checked rooms (or area): it changes when any of them changes.")] string Fingerprint);
