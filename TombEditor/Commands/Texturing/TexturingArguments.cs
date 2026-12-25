#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.Texturing;
using TombLib.Utils;

namespace TombEditor.Commands.Texturing;

/// <summary>How a texture is laid over the faces of an area.</summary>
public enum TextureAlignment
{
    /// <summary>Every face shows the whole texture, as the Fill tool and the Texture floor, Texture ceiling and Texture walls commands apply it.</summary>
    PerFace,

    /// <summary>The texture is stretched once across the area, as the Group tool applies it.</summary>
    Stretch
}

/// <summary>How the corners of the texture go to the corners of a face.</summary>
public enum TextureUvMode
{
    /// <summary>The texture is fitted to the shape of the face (the UV fixer of the toolbar on).</summary>
    Fit,

    /// <summary>The corners of the texture go to the corners of the face as they are (the UV fixer off).</summary>
    Raw
}

/// <summary>A kind of faces that <c>textures.apply</c> and <c>textures.clear</c> take; a list of them names the kinds of a rule.</summary>
public enum TextureSurface
{
    /// <summary>The two triangles of the floor of each sector that is not a wall.</summary>
    Floor,

    /// <summary>The two triangles of the ceiling.</summary>
    Ceiling,

    /// <summary>Every wall face that the room draws.</summary>
    Wall,

    /// <summary>The floors, the ceilings and the walls.</summary>
    All
}

/// <summary>A part of the walls that a rule takes.</summary>
public enum TextureWallPart
{
    /// <summary>The QA face and the extra floor splits: the step up to the floor of the next sector.</summary>
    FloorStep,

    /// <summary>The face of a wall between floor and ceiling.</summary>
    Middle,

    /// <summary>The WS face and the extra ceiling splits.</summary>
    CeilingStep
}

/// <summary>A side of the sectors that a rule takes wall faces on.</summary>
public enum TextureWallSide
{
    /// <summary>North on the 2D map.</summary>
    PositiveZ,

    /// <summary>South on the 2D map.</summary>
    NegativeZ,

    /// <summary>East on the 2D map.</summary>
    PositiveX,

    /// <summary>West on the 2D map.</summary>
    NegativeX,

    /// <summary>The diagonal of a diagonal wall or step.</summary>
    Diagonal
}

/// <summary>The texture to put on faces: a tile or a rectangle of a level texture, turned, mirrored and blended, or the invisible texture.</summary>
/// <param name="Texture">The index of the level texture.</param>
/// <param name="Tile">The index of a tile of the texture.</param>
/// <param name="TileSize">The edge of a tile, in pixels.</param>
/// <param name="Area">A rectangle of the texture, in pixels.</param>
/// <param name="QuarterTurns">How many times the texture is turned.</param>
/// <param name="Mirror">Whether the texture is mirrored.</param>
/// <param name="BlendMode">The blending mode.</param>
/// <param name="DoubleSided">Whether the faces are drawn from both sides.</param>
/// <param name="Invisible">Whether to make the faces invisible instead.</param>
public sealed record TextureChoice(
    [property: Description("The index of the level texture, as textures.list gives it. Leave it out only with invisible: true.")] int? Texture = null,
    [property: Description("The tile of the texture to use: tiles are squares of tileSize pixels numbered row by row from the top left, as textures.sheet shows them with their numbers. Give tile or area, not both.")] int? Tile = null,
    [property: Description("The edge of a tile in pixels, for tile: 64 by default (the tile of the classic texture pages), from 8 to 1024.")] int TileSize = 64,
    [property: Description("A rectangle of the texture in pixels instead of a tile: x0 and y0 are the left and top edges, x1 and y1 the right and bottom edges, inside the texture.")] TextureRect? Area = null,
    [property: Description("How many quarter turns to turn the texture, from 0 to 3, each the same as one Rotate texture of the editor (Shift+click on a face). Applied after mirror.")] int QuarterTurns = 0,
    [property: Description("Whether to mirror the texture from left to right, as Mirror texture of the editor does (Ctrl+click on a face). A vertical flip is mirror with two quarter turns.")] bool Mirror = false,
    [property: Description("The blending mode: normal (the default), additive, subtract, exclude, screen, lighten, alphaTest or distortion. Which ones the engine of the level takes is checked, as the blending list of the texture panel shows them: TR1 and TR2 have normal, and additive too when the extra blending modes of the level settings are on; TR3, TR4, TRNG and TR5 have normal and additive; TR4 and TRNG with the extra blending modes on have the first six; Tomb Engine has all of them.")] BlendMode BlendMode = BlendMode.Normal,
    [property: Description("Whether the faces are drawn from both sides; meant for faces that are portals, such as a window between two rooms.")] bool DoubleSided = false,
    [property: Description("Make the faces invisible instead of textured: they are not drawn in the game. Give no texture, tile or area with it. Depending on the settings of the user, a room whose face becomes invisible may be switched to an outside room (a skybox), which the answer reports.")] bool Invisible = false);

/// <summary>Which faces of an area to texture.</summary>
/// <param name="Surfaces">The kinds of faces.</param>
/// <param name="Slope">The slope filter for floors and ceilings.</param>
/// <param name="WallParts">The parts of the walls.</param>
/// <param name="WallSides">The sides of the walls.</param>
/// <param name="Opening">The portal filter for floors and ceilings.</param>
/// <param name="Half">The filter of the triangles of floors and ceilings.</param>
public sealed record TextureFaceRule(
    [property: Description("The kinds of faces: floor (both triangles of the floor of each sector that is not a wall), ceiling, wall (every wall face that the room draws), or all.")] IReadOnlyList<TextureSurface> Surfaces,
    [property: Description("Which floor and ceiling faces to take by their slope: any (the default), flat (every corner at one height), sloped (tilted at all) or steep (the slopes Lara slides on: tilted by more than 2 clicks, 512 units, along X or Z across one sector, in TombEngine by 36 degrees or more). Walls are not filtered by it.")] FaceSlope Slope = FaceSlope.Any,
    [property: Description("Which parts of the walls to take, or all when left out: floorStep (the QA face and the extra floor splits: the step up to the floor of the next sector), middle (the face of a wall between floor and ceiling) and ceilingStep (the WS face and the extra ceiling splits).")] IReadOnlyList<TextureWallPart>? WallParts = null,
    [property: Description("Which sides of the sectors to take wall faces on, or all when left out: positiveZ (north on the 2D map), negativeZ (south), positiveX (east), negativeX (west) and diagonal.")] IReadOnlyList<TextureWallSide>? WallSides = null,
    [property: Description("Which floor and ceiling faces to take by the floor or ceiling portal they lie in: any (the default), portal (only the faces that open into the other room: a water surface) or solid (only the rest, the solid triangle beside a portal that covers half a sector among them; the solid half of a diagonal wall is left out). A sector that only half opens but is drawn as one square shows the surface of the portal, so it counts as portal. Walls are not filtered by it.")] FaceOpening Opening = FaceOpening.Any,
    [property: Description("Which of the two triangles of each floor and ceiling to take: any (the default, both), higher or lower (one of them, only in the sectors where one is higher: the top or the foot of a triangular step). Walls are not filtered by it.")] FaceHalf Half = FaceHalf.Any);

/// <summary>A face of a sector of a room.</summary>
/// <param name="X">The X of the sector.</param>
/// <param name="Z">The Z of the sector.</param>
/// <param name="Face">The face.</param>
public sealed record FaceAddress(
    [property: Description("The X of the sector, in sectors from the corner of the room.")] int X,
    [property: Description("The Z of the sector, in sectors from the corner of the room.")] int Z,
    [property: Description("The face, with the names that sectors.get uses: floor and floor_Triangle2 (the two triangles of the floor), ceiling and ceiling_Triangle2, or wall_<Side>_<Part> such as wall_PositiveX_QA; wall_Diagonal_QA_Reverse and wall_Diagonal_WS_Reverse are the wall past the point where the halves of a diagonal step cross.")] SectorFace Face);

/// <summary>The arguments of <c>textures.apply</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Faces">Which faces of the sectors to texture.</param>
/// <param name="Texture">The texture.</param>
/// <param name="Area">The sectors to texture, or <see langword="null"/> for the whole room.</param>
/// <param name="Alignment">How the texture is laid over the faces.</param>
/// <param name="UvMode">How the corners of the texture go to the corners of a face.</param>
public sealed record ApplyTextureArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("Which faces of the sectors to texture.")] TextureFaceRule Faces,
    [property: Description("The texture to put on the faces.")] TextureChoice Texture,
    [property: Description("The sectors to texture, in the coordinates of the room; the whole room when left out.")] SectorRect? Area = null,
    [property: Description("perFace (the default): every face shows the whole texture, so a tile repeats sector by sector. stretch: the texture is stretched once across the area, as the Group tool does: each floor or ceiling sector shows its part, and on the walls the texture runs along each side of the area and over the height of its walls (every face of the wall sectors and the middle faces; the floor and ceiling steps between floor sectors are left as they are, texture them with perFace). With stretch, wallParts and wallSides must be left out.")] TextureAlignment Alignment = TextureAlignment.PerFace,
    [property: Description("fit (the default): the texture is fitted to the shape of each face, cut to a triangle on a triangular face and to the height of a wall face with a sloped edge, so it is not squeezed. raw: the corners of the texture go to the corners of the face as they are.")] TextureUvMode UvMode = TextureUvMode.Fit);

/// <summary>The arguments of <c>textures.apply-faces</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Faces">The faces.</param>
/// <param name="Texture">The texture.</param>
/// <param name="UvMode">How the corners of the texture go to the corners of a face.</param>
public sealed record ApplyFaceTexturesArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The faces to texture, at most 256. Faces that the room does not draw are skipped and listed in the answer (sectors.get with faces lists the textured ones and tells which are drawn).")] IReadOnlyList<FaceAddress> Faces,
    [property: Description("The texture to put on every face; each face shows the whole texture.")] TextureChoice Texture,
    [property: Description("fit (the default): the texture is fitted to the shape of each face. raw: the corners of the texture go to the corners of the face as they are.")] TextureUvMode UvMode = TextureUvMode.Fit);

/// <summary>The arguments of <c>textures.clear</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Faces">Which faces of the sectors to clear.</param>
/// <param name="Area">The sectors, or <see langword="null"/> for the whole room.</param>
public sealed record ClearTexturesArguments(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("Which faces of the sectors to clear.")] TextureFaceRule Faces,
    [property: Description("The sectors to clear, in the coordinates of the room; the whole room when left out.")] SectorRect? Area = null);

/// <summary>The arguments of <c>textures.copy-room</c>.</summary>
/// <param name="SourceRoom">The slot of the room to copy from.</param>
/// <param name="TargetRoom">The slot of the room to copy to.</param>
/// <param name="SourceArea">The sectors to copy, or <see langword="null"/> for the whole room.</param>
/// <param name="TargetX">The X of the target sector that takes the lowest corner of the source area.</param>
/// <param name="TargetZ">The Z of the target sector that takes the lowest corner of the source area.</param>
public sealed record CopyRoomTexturingArguments(
    [property: Description("The slot of the room to copy the texturing from.")] int SourceRoom,
    [property: Description("The slot of the room to copy the texturing to; it may be the source room, to repeat the texturing of one part in another.")] int TargetRoom,
    [property: Description("The sectors of the source room to copy, in its coordinates; the whole room when left out.")] SectorRect? SourceArea = null,
    [property: Description("The X of the sector of the target room that takes the texturing of the lowest corner (x0, z0) of the source area; the same X as the source when left out.")] int? TargetX = null,
    [property: Description("The Z of the sector of the target room that takes the texturing of the lowest corner (x0, z0) of the source area; the same Z as the source when left out.")] int? TargetZ = null);

/// <summary>The arguments of <c>textures.load</c>.</summary>
/// <param name="Paths">The image files.</param>
public sealed record LoadTexturesArguments(
    [property: Description("The image files to load as level textures (png, tga, bmp, jpg, dds and the other formats of the editor), at most 16: full paths, or paths relative to the folder of the level file when the level is saved. A file that is already a level texture is refused.")] IReadOnlyList<string> Paths);

/// <summary>The arguments of <c>textures.remove</c>.</summary>
/// <param name="Texture">The index of the level texture.</param>
/// <param name="Fingerprint">The fingerprint of <c>textures.list</c>.</param>
public sealed record RemoveTextureArguments(
    [property: Description("The index of the level texture to remove, as textures.list gives it.")] int Texture,
    [property: Description("The fingerprint of textures.list (or of the answer of the last textures or animatedSets command). The command refuses when the textures or the animated sets changed since, so a stale index removes nothing.")] string Fingerprint);

/// <summary>A frame of an animated texture set.</summary>
/// <param name="Texture">The index of the level texture.</param>
/// <param name="Tile">The index of a tile of the texture.</param>
/// <param name="TileSize">The edge of a tile, in pixels.</param>
/// <param name="Area">A rectangle of the texture, in pixels.</param>
/// <param name="Repeat">How many times the frame is shown in a row.</param>
public sealed record AnimatedFrameChoice(
    [property: Description("The index of the level texture of the frame, as textures.list gives it.")] int Texture,
    [property: Description("The tile of the texture that the frame shows, numbered as textures.sheet shows them. Give tile or area, not both.")] int? Tile = null,
    [property: Description("The edge of a tile in pixels, for tile: 64 by default, from 8 to 1024.")] int TileSize = 64,
    [property: Description("A rectangle of the texture in pixels instead of a tile: x0 and y0 are the left and top edges, x1 and y1 the right and bottom edges.")] TextureRect? Area = null,
    [property: Description("How many times the frame is shown in a row, from 1 (the default) to 255.")] int Repeat = 1);

/// <summary>The arguments of <c>animatedSets.add</c>.</summary>
/// <param name="Frames">The frames.</param>
/// <param name="Name">The name of the set, or <see langword="null"/> for none.</param>
/// <param name="Type">The kind of animation.</param>
/// <param name="Fps">The speed of a frame animation.</param>
/// <param name="UvRotate">The UV rotation speed of the legacy engines.</param>
/// <param name="TenUvRotateDirection">The direction of the UV rotation in Tomb Engine.</param>
/// <param name="TenUvRotateSpeed">The speed of the UV rotation in Tomb Engine.</param>
public sealed record AddAnimatedSetArguments(
    [property: Description("The frames, in the order in which they are shown, at least 1 and at most 256. Faces that show the first frame (the same texture and rectangle) are animated in the game, so texture the faces with the first frame.")] IReadOnlyList<AnimatedFrameChoice> Frames,
    [property: Description("The name of the set; the set has no name when left out.")] string? Name = null,
    [property: Description("The kind of animation: frames (the default, every engine), uvRotate (TR4, TRNG, TR5 and Tomb Engine: the texture scrolls), video (Tomb Engine) or pFrames (TRNG). A kind that the engine of the level does not play is refused, and so are riverRotate and halfRotate, which no engine plays now.")] AnimatedTextureAnimationType Type = AnimatedTextureAnimationType.Frames,
    [property: Description("The speed of a frame animation in frames per second, above 0 and at most 120; 16 when left out.")] float? Fps = null,
    [property: Description("The UV rotation speed of a uvRotate set in the legacy engines, from -64 to 64; 0 (the default) takes the speed from the script.")] int? UvRotate = null,
    [property: Description("The direction of the UV rotation of a uvRotate set in Tomb Engine, in degrees from -360 to 360; 0 when left out.")] float? TenUvRotateDirection = null,
    [property: Description("The speed of the UV rotation of a uvRotate set in Tomb Engine, from 0 to 120; 1 (the default speed) when left out.")] float? TenUvRotateSpeed = null);

/// <summary>The arguments of <c>animatedSets.edit</c>.</summary>
/// <param name="Set">The index of the set.</param>
/// <param name="Fingerprint">The fingerprint of <c>textures.list</c>.</param>
/// <param name="Name">The new name.</param>
/// <param name="Type">The new kind of animation.</param>
/// <param name="Fps">The new speed of a frame animation.</param>
/// <param name="UvRotate">The new UV rotation speed of the legacy engines.</param>
/// <param name="TenUvRotateDirection">The new direction of the UV rotation in Tomb Engine.</param>
/// <param name="TenUvRotateSpeed">The new speed of the UV rotation in Tomb Engine.</param>
/// <param name="Frames">The new frames.</param>
public sealed record EditAnimatedSetArguments(
    [property: Description("The index of the animated texture set, as textures.list gives it.")] int Set,
    [property: Description("The fingerprint of textures.list (or of the answer of the last textures or animatedSets command). The command refuses when the textures or the animated sets changed since.")] string Fingerprint,
    [property: Description("The new name; unchanged when left out, and an empty text clears it.")] string? Name = null,
    [property: Description("The new kind of animation: frames, uvRotate, video or pFrames, as the engine of the level plays them; unchanged when left out.")] AnimatedTextureAnimationType? Type = null,
    [property: Description("The new speed of a frame animation in frames per second, above 0 and at most 120; unchanged when left out.")] float? Fps = null,
    [property: Description("The new UV rotation speed of the legacy engines, from -64 to 64; unchanged when left out.")] int? UvRotate = null,
    [property: Description("The new direction of the UV rotation in Tomb Engine, in degrees from -360 to 360; unchanged when left out.")] float? TenUvRotateDirection = null,
    [property: Description("The new speed of the UV rotation in Tomb Engine, from 0 to 120; unchanged when left out.")] float? TenUvRotateSpeed = null,
    [property: Description("The new frames, which replace all frames of the set, at least 1 and at most 256; unchanged when left out.")] IReadOnlyList<AnimatedFrameChoice>? Frames = null);

/// <summary>The arguments of <c>animatedSets.remove</c>.</summary>
/// <param name="Set">The index of the set.</param>
/// <param name="Fingerprint">The fingerprint of <c>textures.list</c>.</param>
public sealed record RemoveAnimatedSetArguments(
    [property: Description("The index of the animated texture set to remove, as textures.list gives it. The faces keep their textures; they only stop being animated.")] int Set,
    [property: Description("The fingerprint of textures.list (or of the answer of the last textures or animatedSets command). The command refuses when the textures or the animated sets changed since.")] string Fingerprint);

/// <summary>An area of a level texture: a tile or a rectangle.</summary>
/// <param name="Texture">The index of the level texture.</param>
/// <param name="Tile">The tile, or <see langword="null"/> for <paramref name="Area"/>.</param>
/// <param name="TileSize">The edge of a tile, in pixels.</param>
/// <param name="Area">A rectangle in pixels, or <see langword="null"/> for <paramref name="Tile"/>.</param>
public sealed record TextureRegion(
    [property: Description("The index of the level texture, as textures.list gives it.")] int Texture,
    [property: Description("The tile of the texture: tiles are squares of tileSize pixels numbered row by row from the top left, as textures.sheet shows them. Give tile or area, not both.")] int? Tile = null,
    [property: Description("The edge of a tile in pixels, for tile: 64 by default, from 8 to 1024.")] int TileSize = 64,
    [property: Description("A rectangle of the texture in pixels instead of a tile: x0 and y0 are the left and top edges, x1 and y1 the right and bottom edges, inside the texture.")] TextureRect? Area = null);

/// <summary>The arguments of <c>textures.replace</c>.</summary>
/// <param name="From">The area whose faces are moved.</param>
/// <param name="To">The area that the faces get, or <see langword="null"/> to take their texture away.</param>
/// <param name="Rooms">The slots of the rooms, or <see langword="null"/> for every room.</param>
/// <param name="AnimatedSets">Whether the frames of the animated texture sets are moved too.</param>
public sealed record ReplaceTextureArguments(
    [property: Description("The area of a texture to replace: every face whose texture lies wholly inside it (borders included) is moved, as Remap texture of the Tools menu does.")] TextureRegion From,
    [property: Description("The area that takes its place, in the same or another texture. It may be larger or smaller than from, by the same factor across and down (the scaling of Remap texture). Leave it out to take the texture of the faces away (Untexture completely of Remap texture).")] TextureRegion? To = null,
    [property: Description("The slots of the rooms to replace in; every room when left out.")] IReadOnlyList<int>? Rooms = null,
    [property: Description("Whether the frames of the animated texture sets that use from are moved too (removed from their sets when to is left out); true by default, as Remap animated textures of Remap texture.")] bool AnimatedSets = true);

/// <summary>The arguments of <c>textures.get-tile-maps</c>.</summary>
/// <param name="Texture">The index of the level texture.</param>
/// <param name="Area">The area in pixels, or <see langword="null"/> for the whole texture.</param>
public sealed record GetTileMapsArguments(
    [property: Description("The index of the level texture, as textures.list gives it.")] int Texture,
    [property: Description("The area of the texture to read, in pixels: x0 and y0 are the left and top edges, x1 and y1 the right and bottom edges. It must lie on the grid of squares of 64 pixels (edges that are multiples of 64 or the right and bottom edges of the texture) and hold at most 1024 squares. The whole texture when left out.")] TextureRect? Area = null);

/// <summary>The arguments of <c>textures.set-footstep</c>.</summary>
/// <param name="Area">The squares of the texture.</param>
/// <param name="Sound">The footstep sound.</param>
public sealed record SetFootstepArguments(
    [property: Description("The area of a level texture whose squares get the sound. The sounds are kept per square of 64 pixels, as the Texture sounds window shows them, so the area must lie on that grid: its edges are multiples of 64 pixels or the right and bottom edges of the texture. A tile of 64 pixels or more (tileSize 64, 128, ...) always does.")] TextureRegion Area,
    [property: Description("The footstep sound: mud, snow, sand, gravel, ice, water, stone, wood, metal, marble, grass, concrete, oldWood, oldMetal, custom1 or custom2, and custom3 to custom8 in Tomb Engine only, as the Texture sounds window lists them. The last value, count, is not a sound and is refused. TR1 and TR2 levels have no footstep sounds and are refused.")] TextureFootStep.Type Sound);

/// <summary>The arguments of <c>textures.set-bump</c>.</summary>
/// <param name="Area">The squares of the texture.</param>
/// <param name="Level">The bump mapping level.</param>
public sealed record SetBumpArguments(
    [property: Description("The area of a level texture whose squares get the bump level. The levels are kept per square of 64 pixels, as the Bump maps window shows them, so the area must lie on that grid: its edges are multiples of 64 pixels or the right and bottom edges of the texture.")] TextureRegion Area,
    [property: Description("The bump mapping level: none, level1, level2 or level3. Only TR4 and TRNG levels and Tomb Engine levels have bump maps, and a texture with a custom bump map file is refused, as the Bump maps window refuses it.")] BumpMappingLevel Level);
