#nullable enable

using System.Collections.Generic;
using System.ComponentModel;

namespace WadTool.Commands;

/// <summary>The arguments of <c>static.import</c>.</summary>
/// <param name="Path">The 3D file to import.</param>
/// <param name="Slot">The slot of the new static, or <see langword="null"/> for the first free one.</param>
/// <param name="Preset">The import preset, or <see langword="null"/> for the default.</param>
/// <param name="Scale">World units per unit of the file, or <see langword="null"/> for the scale of the preset.</param>
public sealed record ImportStaticArguments(
    [property: Description("The full path of the 3D file to import (for example .obj, .fbx, .dae, .gltf or .mqo); its textures are read from the paths that the file names.")] string Path,
    [property: Description("The slot (type id) of the new static in the destination wad, which must be free; without it the first free slot.")] uint? Slot = null,
    [property: Description("The name of an import preset of the 3D import window, which sets the scale and the axes, for example \"Normal scale to TR scale\"; without it the preset that the user used last, or the first one.")] string? Preset = null,
    [property: Description("World units per unit of the file, 420 for a model of a real thing in metres. Without it that of the preset, which is 1024 (a sector) for most of them.")] float? Scale = null);

/// <summary>The arguments of <c>mesh.import</c>.</summary>
/// <param name="Id">The moveable or static of the destination wad.</param>
/// <param name="Path">The 3D file to import.</param>
/// <param name="Bone">The bone of a moveable whose mesh is replaced.</param>
/// <param name="Preset">The import preset, or <see langword="null"/> for the default.</param>
/// <param name="FitBoxes">Whether the boxes of a static become the bounds of the new mesh.</param>
/// <param name="Scale">World units per unit of the file, or <see langword="null"/> for the scale of the preset.</param>
public sealed record ImportMeshArguments(
    [property: Description("The moveable or the static of the destination wad whose mesh the imported mesh replaces.")] WadObjectIdArgument Id,
    [property: Description("The full path of the 3D file to import (for example .obj, .fbx, .dae, .gltf or .mqo); all its meshes are merged into one.")] string Path,
    [property: Description("For a moveable, the index of the bone whose mesh is replaced, as object.get lists the bones; leave it out for a static.")] int? Bone = null,
    [property: Description("The name of an import preset of the 3D import window, for example \"Normal scale to TR scale\"; without it the preset that the user used last, or the first one.")] string? Preset = null,
    [property: Description("For a static: whether its visibility and collision boxes become the bounds of the new mesh, as the static editor does (the default).")] bool FitBoxes = true,
    [property: Description("World units per unit of the file, as for static.import.")] float? Scale = null);

/// <summary>The arguments of <c>mesh.export</c>.</summary>
/// <param name="Id">The moveable or static.</param>
/// <param name="Path">The 3D file to write.</param>
/// <param name="Bone">The bone of a moveable whose mesh is exported.</param>
/// <param name="Area">The wad of the object.</param>
/// <param name="Preset">The export preset, or <see langword="null"/> for the default.</param>
/// <param name="Overwrite">Whether to replace an existing file.</param>
public sealed record ExportMeshArguments(
    [property: Description("The moveable or the static whose mesh is exported.")] WadObjectIdArgument Id,
    [property: Description("The full path of the 3D file to write: .obj, .dae, .gltf, .x3d or .mqo. The textures are written next to it.")] string Path,
    [property: Description("For a moveable, the index of the bone whose mesh is exported, as object.get lists the bones; leave it out for a static.")] int? Bone = null,
    [property: Description("The wad that holds the object: destination (the default) or source.")] string? Area = null,
    [property: Description("The name of an export preset of the 3D export window: \"Normal scale\" (one sector is one unit) or \"Keep original TR scale\"; without it the preset that the user used last, or the first one.")] string? Preset = null,
    [property: Description("Whether to replace an existing file. Without it an existing file refuses the command.")] bool Overwrite = false);

/// <summary>The arguments of <c>texture.replace</c>.</summary>
/// <param name="Id">The moveable or static of the destination wad.</param>
/// <param name="Index">The index of the texture, as <c>textures.list</c> gave it.</param>
/// <param name="Path">The image file that replaces the texture.</param>
/// <param name="Fingerprint">The fingerprint of the texture list that the index belongs to.</param>
/// <param name="External">Whether the texture keeps the path of the image.</param>
public sealed record ReplaceTextureArguments(
    [property: Description("The moveable or the static of the destination wad whose meshes use the texture.")] WadObjectIdArgument Id,
    [property: Description("The index of the texture in the list of textures.list for the object.")] int Index,
    [property: Description("The full path of the image that replaces the texture (.png, .tga, .bmp, .jpg); at most 2048 by 2048 pixels and at least as large as the area of the texture that the polygons use. Magenta (255, 0, 255) becomes transparent.")] string Path,
    [property: Description("The fingerprint that textures.list answered for the object. With it the command is refused when the textures changed since, because the index may name another texture.")] string? Fingerprint = null,
    [property: Description("Whether the texture keeps the path of the image as an external texture, which the level compiler reads again; without it the image is embedded in the wad.")] bool External = false);

/// <summary>The arguments of <c>texture.export</c>.</summary>
/// <param name="Id">The moveable or static.</param>
/// <param name="Index">The index of the texture, as <c>textures.list</c> gave it.</param>
/// <param name="Path">The image file to write.</param>
/// <param name="Area">The wad of the object.</param>
/// <param name="Fingerprint">The fingerprint of the texture list that the index belongs to.</param>
/// <param name="Overwrite">Whether to replace an existing file.</param>
public sealed record ExportTextureArguments(
    [property: Description("The moveable or the static whose meshes use the texture.")] WadObjectIdArgument Id,
    [property: Description("The index of the texture in the list of textures.list for the object.")] int Index,
    [property: Description("The full path of the image to write: .png, .bmp or .jpg.")] string Path,
    [property: Description("The wad that holds the object: destination (the default) or source.")] string? Area = null,
    [property: Description("The fingerprint that textures.list answered for the object. With it the command is refused when the textures changed since.")] string? Fingerprint = null,
    [property: Description("Whether to replace an existing file. Without it an existing file refuses the command.")] bool Overwrite = false);

/// <summary>A texture that the meshes of an object use, as <c>textures.list</c> answers it.</summary>
/// <param name="Index">The index of the texture, which the texture commands take.</param>
/// <param name="Name">The name of the texture.</param>
/// <param name="Width">The width of the image.</param>
/// <param name="Height">The height of the image.</param>
/// <param name="Polygons">The number of polygons of the object that use it.</param>
/// <param name="External">The file of an external texture, or <see langword="null"/> for an embedded one.</param>
public sealed record TextureSummary(
    [property: Description("The index of the texture, which texture.replace and texture.export take.")] int Index,
    [property: Description("The name of the texture: the name of its file, or Untitled with its size.")] string Name,
    [property: Description("The width of the image, in pixels.")] int Width,
    [property: Description("The height of the image, in pixels.")] int Height,
    [property: Description("The number of polygons of the object that use the texture.")] int Polygons,
    [property: Description("The file of an external texture, or null for a texture that is embedded in the wad.")] string? External);

/// <summary>What <c>textures.list</c> and <c>texture.replace</c> answer.</summary>
/// <param name="Area">The wad of the object.</param>
/// <param name="Id">The object.</param>
/// <param name="Fingerprint">The fingerprint of the list.</param>
/// <param name="Textures">The textures, in the order in which the meshes first use them.</param>
public sealed record TextureList(
    [property: Description("The wad of the object: destination or source.")] string Area,
    [property: Description("The object.")] WadObjectIdArgument Id,
    [property: Description("The fingerprint of the list, which texture.replace and texture.export take to check that the indices still name the same textures.")] string Fingerprint,
    [property: Description("The textures of the meshes of the object, in the order in which the bones (then the skin) first use them.")] IReadOnlyList<TextureSummary> Textures) : WadEditAnswer;
