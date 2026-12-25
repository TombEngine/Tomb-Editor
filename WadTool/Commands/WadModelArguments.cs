#nullable enable

using System.Collections.Generic;
using System.ComponentModel;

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
