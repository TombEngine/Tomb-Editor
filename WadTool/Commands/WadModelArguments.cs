#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Serialization;

namespace WadTool.Commands;

/// <summary>The arguments of <c>model.export</c>.</summary>
/// <param name="Id">The moveable.</param>
/// <param name="Path">The 3D file to write.</param>
/// <param name="Animations">The indices of the animations, or <see langword="null"/> for all.</param>
/// <param name="Area">The wad of the moveable.</param>
/// <param name="Preset">The export preset, or <see langword="null"/> for the default.</param>
/// <param name="Overwrite">Whether to replace an existing file.</param>
/// <param name="Fingerprint">The fingerprint of the animation list of the moveable.</param>
public sealed record ExportModelArguments(
    [property: Description("The moveable to export.")] WadObjectIdArgument Id,
    [property: Description(
        "The full path of the 3D file to write. .gltf (recommended), .fbx and .dae hold the bones, the meshes and the animations; .obj, .mqo and .x3d hold only the meshes, in the pose of the "
        + "first key frame of the model. The textures are written next to it, with its name.")] string Path,
    [property: Description("The indices of the animations to write, as animations.list gives them. Left out, every animation; an empty list, none.")] IReadOnlyList<int>? Animations = null,
    [property: Description("The wad that holds the moveable: destination (the default) or source.")] string? Area = null,
    [property: Description("The name of an export preset of the 3D export window: \"Normal scale\" (one sector is one unit) or \"Keep original TR scale\"; without it the preset that the user used last, or the first one.")] string? Preset = null,
    [property: Description("Whether to replace an existing file. Without it an existing file refuses the command.")] bool Overwrite = false,
    [property: Description("The fingerprint that animations.list answered for the moveable. With it the command is refused when the animations changed since.")] string? Fingerprint = null);

/// <summary>What <c>model.export</c> answers.</summary>
/// <param name="Path">The file that was written.</param>
/// <param name="Animations">The number of animations in it.</param>
/// <param name="Textures">The textures that were written next to it.</param>
/// <param name="Notes">What the file does not have.</param>
public sealed record ExportModelResult(
    [property: Description("The full path of the file that was written.")] string Path,
    [property: Description("The number of animations in the file.")] int Animations,
    [property: Description("The full paths of the texture files that were written next to it.")] IReadOnlyList<string> Textures,
    [property: Description("What the file does not have, in words, to tell the user.")] IReadOnlyList<string> Notes);

/// <summary>The arguments of <c>model.resize</c>.</summary>
/// <param name="Id">The moveable or the static.</param>
/// <param name="Factor">The factor along all axes.</param>
/// <param name="X">The factor of the width.</param>
/// <param name="Y">The factor of the height.</param>
/// <param name="Z">The factor of the depth.</param>
/// <param name="Movement">Whether the movement of the animations gets the factors too.</param>
/// <param name="OfOriginal">Whether the factors count from the original size.</param>
public sealed record ResizeModelArguments(
    [property: Description("The moveable or the static of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("One factor for all axes, above 0: 2 makes the object twice as large, 0.5 half as large. Give this or x, y and z.")] float? Factor = null,
    [property: Description("The factor along X, the width; 1 when it is left out.")] float? X = null,
    [property: Description("The factor along Y, the height; 1 when it is left out.")] float? Y = null,
    [property: Description("The factor along Z, the depth; 1 when it is left out.")] float? Z = null,
    [property: Description("Whether the speeds, the jump distances and the position changes of the animations get the factors too, so that the feet do not slide. Turn it off when the object must move as far as before, such as Lara, whose moves fit the sectors of a level.")] bool Movement = true,
    [property: Description("Whether the factors count from the original size, which the object remembers, instead of the size that it has now: 2 then makes it twice as large as it once was, and factor 1 gives the original back, movement included. When movement is false, the animations get their original movement.")] bool OfOriginal = false);

/// <summary>What <c>model.resize</c> answers.</summary>
/// <param name="Changed">Whether something changed.</param>
/// <param name="Width">The size along X.</param>
/// <param name="Height">The size along Y.</param>
/// <param name="Depth">The size along Z.</param>
/// <param name="Notes">What to tell the user.</param>
/// <param name="Scale">The remembered scale.</param>
public sealed record ResizeModelResult(
    [property: Description("Whether something changed; false when the object has the wanted size already, and then there is no undo step.")] bool Changed,
    [property: Description("The size along X in world units (1024 are a sector), a moveable in its first key frame.")] float Width,
    [property: Description("The size along Y in world units.")] float Height,
    [property: Description("The size along Z in world units.")] float Depth,
    [property: Description("What the result needs or shows, in words, to tell the user.")] IReadOnlyList<string> Notes,
    [property: Description("The scale that the object remembers now. It is left out when the object has its original size.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ScaleValue? Scale = null) : WadEditAnswer;
