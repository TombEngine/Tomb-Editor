#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Serialization;
using TombEditor.Commands.LevelInfo;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.Utils;

namespace TombEditor.Commands.Texturing;

/// <summary>What <c>textures.apply</c>, <c>textures.apply-faces</c> and <c>textures.clear</c> answer.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Area">The sectors that the command worked on.</param>
/// <param name="FacesMatched">The faces that the command took.</param>
/// <param name="FacesChanged">The faces whose texture changed.</param>
/// <param name="Changed">The first faces whose texture changed.</param>
/// <param name="MoreChanged">The changed faces that are not listed.</param>
/// <param name="RoomSetToOutside">Whether the room was switched to an outside room.</param>
/// <param name="Fingerprint">The fingerprint of the face textures of the area.</param>
/// <param name="AlikeTriangles">The first floors and ceilings whose two triangles are not alike and got the same texture.</param>
/// <param name="MoreAlikeTriangles">The number of them that are not listed.</param>
/// <param name="Skipped">The faces of a list that the room does not draw, or <see langword="null"/> when it draws all of them.</param>
public sealed record TexturingResult(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sectors that the command worked on, in the coordinates of the room.")] SectorRect Area,
    [property: Description("The number of faces that the faces rule or the list took.")] int FacesMatched,
    [property: Description("The number of faces whose texture changed; a face that already had the texture is not counted.")] int FacesChanged,
    [property: Description("The faces whose texture changed, at most 64; read their textures back with sectors.get and faces: true.")] IReadOnlyList<FaceAddress> Changed,
    [property: Description("The number of changed faces that are not listed in changed.")] int MoreChanged,
    [property: Description("Whether the room was switched to an outside room (a skybox) because a face became invisible, as the settings of the user ask.")] bool RoomSetToOutside,
    [property: Description("The fingerprint of the textures of every face of the area after the change.")] string Fingerprint,
    [property: Description("Only for textures.apply: the floors and ceilings whose two triangles got the same texture although they are not alike, at most 32: first the ones where one triangle is a portal, such as a water surface, and the other is solid, then triangular steps, then a flat triangle beside a slope. Look at each: the edge of a pool and the top of a step mostly want a texture of their own (apply again with opening or half). Left out when there are none.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<AlikeTriangles>? AlikeTriangles = null,
    [property: Description("The number of such floors and ceilings that are not listed.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    int MoreAlikeTriangles = 0,
    [property: Description("Only for textures.apply-faces: the faces of the list that the room does not draw, which got no texture. Left out when there are none.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<FaceAddress>? Skipped = null);

/// <summary>A floor or a ceiling whose two triangles are not alike and got the same texture.</summary>
/// <param name="X">The X of the sector.</param>
/// <param name="Z">The Z of the sector.</param>
/// <param name="Triangles">The triangles.</param>
public sealed record AlikeTriangles(
    [property: Description("The X of the sector, in sectors from the corner of the room.")] int X,
    [property: Description("The Z of the sector, in sectors from the corner of the room.")] int Z,
    [property: Description("The two triangles and how they differ, as sectors.get gives them; their faces tell the floor from the ceiling.")] SurfaceTriangles Triangles);

/// <summary>What <c>textures.copy-room</c> answers.</summary>
/// <param name="SourceRoom">The slot of the source room.</param>
/// <param name="SourceArea">The sectors that were copied.</param>
/// <param name="TargetRoom">The slot of the target room.</param>
/// <param name="TargetArea">The sectors that took the texturing.</param>
/// <param name="FacesCopied">The faces whose texture changed.</param>
/// <param name="FacesSkipped">The textured faces of the source that the target does not draw.</param>
/// <param name="Changed">The first faces whose texture changed.</param>
/// <param name="MoreChanged">The changed faces that are not listed.</param>
/// <param name="Fingerprint">The fingerprint of the face textures of the target area.</param>
public sealed record CopyTexturingResult(
    [property: Description("The slot of the room that the texturing was copied from.")] int SourceRoom,
    [property: Description("The sectors of the source room that were copied.")] SectorRect SourceArea,
    [property: Description("The slot of the room that the texturing was copied to.")] int TargetRoom,
    [property: Description("The sectors of the target room that took the texturing.")] SectorRect TargetArea,
    [property: Description("The number of faces of the target whose texture changed.")] int FacesCopied,
    [property: Description("The number of textured faces of the source that the target room does not draw (where the rooms differ in shape), which were left out.")] int FacesSkipped,
    [property: Description("The faces of the target whose texture changed, at most 64.")] IReadOnlyList<FaceAddress> Changed,
    [property: Description("The number of changed faces that are not listed in changed.")] int MoreChanged,
    [property: Description("The fingerprint of the textures of every face of the target area after the change.")] string Fingerprint);

/// <summary>What <c>textures.load</c> answers.</summary>
/// <param name="Loaded">The textures that were added.</param>
/// <param name="Fingerprint">The fingerprint of <c>textures.list</c>.</param>
public sealed record LoadTexturesResult(
    [property: Description("The textures that were added, with their new indexes, at the end of the list.")] IReadOnlyList<LevelTextureInfo> Loaded,
    [property: Description("The fingerprint that textures.list answers now; pass it to the next command that names a texture or an animated set by its index.")] string Fingerprint);

/// <summary>What <c>textures.remove</c> answers.</summary>
/// <param name="Removed">The name of the texture.</param>
/// <param name="FacesUntextured">The faces that lost their texture.</param>
/// <param name="FramesRemoved">The frames of animated sets that were removed.</param>
/// <param name="Fingerprint">The fingerprint of <c>textures.list</c>.</param>
public sealed record RemoveTextureResult(
    [property: Description("The name of the texture that was removed. The textures after it moved down by one index.")] string Removed,
    [property: Description("The number of faces in the level that showed the texture and are untextured now.")] int FacesUntextured,
    [property: Description("The number of frames of animated texture sets that showed the texture and were removed; a set left without frames is removed.")] int FramesRemoved,
    [property: Description("The fingerprint that textures.list answers now.")] string Fingerprint);

/// <summary>What <c>animatedSets.add</c> and <c>animatedSets.edit</c> answer.</summary>
/// <param name="Set">The set.</param>
/// <param name="Fingerprint">The fingerprint of <c>textures.list</c>.</param>
public sealed record AnimatedSetResult(
    [property: Description("The animated texture set as textures.list gives it, with its index.")] AnimatedSetInfo Set,
    [property: Description("The fingerprint that textures.list answers now.")] string Fingerprint);

/// <summary>What <c>animatedSets.remove</c> answers.</summary>
/// <param name="Removed">The set that was removed.</param>
/// <param name="Fingerprint">The fingerprint of <c>textures.list</c>.</param>
public sealed record RemoveAnimatedSetResult(
    [property: Description("The set that was removed, as textures.list gave it. The sets after it moved down by one index.")] AnimatedSetInfo Removed,
    [property: Description("The fingerprint that textures.list answers now.")] string Fingerprint);

/// <summary>What <c>textures.replace</c> answers.</summary>
/// <param name="FacesChanged">The number of faces that were moved.</param>
/// <param name="Rooms">The faces moved in each room that had any.</param>
/// <param name="FramesChanged">The number of frames of animated texture sets that were moved or removed.</param>
/// <param name="To">The destination area in pixels, or <see langword="null"/> when the texture was taken away.</param>
/// <param name="Fingerprint">The fingerprint of <c>textures.list</c>.</param>
public sealed record ReplaceTextureResult(
    [property: Description("The number of faces whose texture was moved to the new area, or taken away.")] int FacesChanged,
    [property: Description("The faces changed in each room that had any.")] IReadOnlyList<RoomFaceCount> Rooms,
    [property: Description("The number of frames of animated texture sets that were moved, or removed when to was left out.")] int FramesChanged,
    [property: Description("The destination area in pixels of the destination texture, or null when the texture was taken away.")] TextureRect? To,
    [property: Description("The fingerprint that textures.list answers now (the frames of the animated sets may have changed); pass it to the next command that names an animated set by its index.")] string Fingerprint);

/// <summary>The number of faces that changed in one room.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Faces">The number of faces.</param>
public sealed record RoomFaceCount(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The number of faces that changed in it.")] int Faces);

/// <summary>What <c>textures.get-tile-maps</c> answers.</summary>
/// <param name="Texture">The index of the level texture.</param>
/// <param name="Area">The area in pixels.</param>
/// <param name="Columns">The squares across the area.</param>
/// <param name="Rows">The squares down the area.</param>
/// <param name="Sounds">The footstep sounds, row by row, or <see langword="null"/> when the version has none.</param>
/// <param name="BumpLevels">The bump mapping levels, row by row, or <see langword="null"/> when the version or the texture has none.</param>
/// <param name="BumpFile">The custom bump map file of the texture, or <see langword="null"/>.</param>
/// <param name="Fingerprint">The fingerprint of <c>textures.list</c>.</param>
public sealed record TileMapsResult(
    [property: Description("The index of the level texture.")] int Texture,
    [property: Description("The area in pixels of the texture that was read.")] TextureRect Area,
    [property: Description("The number of squares of 64 pixels across the area.")] int Columns,
    [property: Description("The number of squares of 64 pixels down the area.")] int Rows,
    [property: Description("The footstep sounds of the squares: one list per row of squares from the top, each with the sound of each square from the left, so row r, entry c is the square whose top left corner is at pixel (x0 + 64c, y0 + 64r) of the area. Null in TR1 and TR2 levels, which have no footstep sounds.")] IReadOnlyList<IReadOnlyList<TextureFootStep.Type>>? Sounds,
    [property: Description("The bump mapping levels of the squares, laid out as sounds. Null when the level has no bump maps (only TR4, TRNG and Tomb Engine levels have them) and when the texture uses a custom bump map file (bumpFile) instead of levels.")] IReadOnlyList<IReadOnlyList<BumpMappingLevel>>? BumpLevels,
    [property: Description("The full path of the custom bump map file of the texture, which takes the place of the bump levels, or null when it has none.")] string? BumpFile,
    [property: Description("The fingerprint that textures.list answers now.")] string Fingerprint);

/// <summary>What <c>textures.set-footstep</c> answers.</summary>
/// <param name="Texture">The index of the level texture.</param>
/// <param name="Area">The area in pixels.</param>
/// <param name="Sound">The sound.</param>
/// <param name="Squares">The squares of the area.</param>
/// <param name="SquaresChanged">The squares whose sound changed.</param>
/// <param name="Fingerprint">The fingerprint of <c>textures.list</c>.</param>
public sealed record SetFootstepResult(
    [property: Description("The index of the level texture.")] int Texture,
    [property: Description("The area in pixels of the texture whose squares got the sound.")] TextureRect Area,
    [property: Description("The footstep sound that the squares have now.")] TextureFootStep.Type Sound,
    [property: Description("The number of squares of 64 pixels in the area.")] int Squares,
    [property: Description("The number of squares whose sound changed; 0 when they had it already, and then no undo step was made.")] int SquaresChanged,
    [property: Description("The fingerprint that textures.list answers now.")] string Fingerprint);

/// <summary>What <c>textures.set-bump</c> answers.</summary>
/// <param name="Texture">The index of the level texture.</param>
/// <param name="Area">The area in pixels.</param>
/// <param name="Level">The bump mapping level.</param>
/// <param name="Squares">The squares of the area.</param>
/// <param name="SquaresChanged">The squares whose level changed.</param>
/// <param name="Fingerprint">The fingerprint of <c>textures.list</c>.</param>
public sealed record SetBumpResult(
    [property: Description("The index of the level texture.")] int Texture,
    [property: Description("The area in pixels of the texture whose squares got the level.")] TextureRect Area,
    [property: Description("The bump mapping level that the squares have now.")] BumpMappingLevel Level,
    [property: Description("The number of squares of 64 pixels in the area.")] int Squares,
    [property: Description("The number of squares whose level changed; 0 when they had it already, and then no undo step was made.")] int SquaresChanged,
    [property: Description("The fingerprint that textures.list answers now.")] string Fingerprint);
