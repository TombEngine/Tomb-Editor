#nullable enable

using System.Collections.Generic;
using System.ComponentModel;

namespace WadTool.Commands;

/// <summary>The arguments of <c>animationFile.list</c>.</summary>
/// <param name="Path">The animation file.</param>
/// <param name="Preset">The animation preset of the 3D importer, or <see langword="null"/> for the default.</param>
public sealed record ListAnimationFileArguments(
    [property: Description(WadAnimationImportTexts.Path)] string Path,
    [property: Description(WadAnimationImportTexts.Preset)] string? Preset = null);

/// <summary>The arguments of <c>animation.import</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="Path">The animation file.</param>
/// <param name="FileAnimationIndex">The index of the animation in the file, or <see langword="null"/>.</param>
/// <param name="FileAnimationName">The name of the animation in the file, or <see langword="null"/>.</param>
/// <param name="Replace">The index of the animation of the moveable to replace, or <see langword="null"/> to add a new animation.</param>
/// <param name="Name">The name of the animation in the moveable, or <see langword="null"/> for the default.</param>
/// <param name="Preset">The animation preset of the 3D importer, or <see langword="null"/> for the default.</param>
/// <param name="FramesOnly">Whether only the key frames of the file are taken.</param>
/// <param name="Fingerprint">The fingerprint of the animation list of the moveable.</param>
public sealed record ImportAnimationArguments(
    [property: Description("The moveable of the destination wad that gets the animation. Its number of bones must be the number of bones that the animation rotates.")] WadObjectIdArgument Id,
    [property: Description(WadAnimationImportTexts.Path)] string Path,
    [property: Description("The index of the animation in the file, as animationFile.list gave it. Give this or fileAnimationName when the file has several animations; leave both out for a file with one.")] int? FileAnimationIndex = null,
    [property: Description("The name of the animation in the file (any case), as animationFile.list gave it, instead of its index.")] string? FileAnimationName = null,
    [property: Description(
        "The index of the animation of the moveable that the imported one replaces, as animations.list gave it; without it the animation is added at the end of the list. A model file "
        + "replaces only the key frames, as with framesOnly. An .anim or .trw file replaces the whole animation with the one of the file, which keeps the name of the replaced animation when the "
        + "file gives none.")] int? Replace = null,
    [property: Description("The name of the animation in the moveable; without it the name of the animation in the file (for a new animation), or the name of the replaced animation as described with replace.")] string? Name = null,
    [property: Description(WadAnimationImportTexts.Preset)] string? Preset = null,
    [property: Description(
        "Take only the key frames of the file, with their frame rate and end frame when the file has them, in place of those of the animation that replace names, which keeps its name, state, "
        + "next animation, speeds, state changes and commands. Frame numbers stay; what is past a new, earlier end goes to the last frame, and the warnings tell it. A model file has no frame "
        + "rate and no collision boxes: those of the replaced animation stay, except that a file with one key frame for each game frame sets the frame rate to 1.")] bool FramesOnly = false,
    [property: Description("The fingerprint that animations.list answered for the moveable. With it the command is refused when the animations changed since, because the index of replace may name another animation.")] string? Fingerprint = null);

/// <summary>An animation of an animation file, as <c>animationFile.list</c> and <c>animation.import</c> answer it.</summary>
/// <param name="Index">The index of the animation in the file.</param>
/// <param name="Name">The name of the animation in the file.</param>
/// <param name="KeyFrames">The number of key frames.</param>
/// <param name="Bones">The number of bones that the key frames rotate.</param>
public sealed record FileAnimationSummary(
    [property: Description("The index of the animation in the file, which fileAnimationIndex of animation.import takes.")] int Index,
    [property: Description("The name of the animation in the file; a .trw file has none, so it is the name of the file.")] string Name,
    [property: Description("The number of key frames.")] int KeyFrames,
    [property: Description("The number of bones that each key frame rotates. The animation fits only a moveable with this number of bones (object.get lists them).")] int Bones);

/// <summary>What <c>animationFile.list</c> answers.</summary>
/// <param name="Path">The full path of the file.</param>
/// <param name="Format">The kind of the file.</param>
/// <param name="HasProperties">Whether the file carries the parameters of the animations.</param>
/// <param name="Animations">The animations of the file.</param>
/// <param name="Warnings">What was read with loss.</param>
public sealed record AnimationFileList(
    [property: Description("The full path of the file.")] string Path,
    [property: Description(WadAnimationImportTexts.Format)] string Format,
    [property: Description(WadAnimationImportTexts.HasProperties)] bool HasProperties,
    [property: Description("The animations of the file, in the order of their indices.")] IReadOnlyList<FileAnimationSummary> Animations,
    [property: Description("What could not be read from the file, in words; empty when everything was read.")] IReadOnlyList<string> Warnings);

/// <summary>What <c>animation.import</c> answers.</summary>
/// <param name="Animation">The animation of the moveable after the import.</param>
/// <param name="Fingerprint">The fingerprint of the animation list after the import.</param>
/// <param name="Count">The number of animations of the moveable.</param>
/// <param name="Replaced">Whether the import replaced an animation.</param>
/// <param name="Format">The kind of the file.</param>
/// <param name="PropertiesFromFile">Whether the parameters of the animation came from the file.</param>
/// <param name="Source">The animation of the file that was imported.</param>
/// <param name="Warnings">What the agent may need to fix.</param>
public sealed record ImportAnimationResult(
    [property: Description("The animation of the moveable after the import, with its index.")] AnimationSummary Animation,
    [property: Description("The fingerprint of the animation list of the moveable after the import, for the next command.")] string Fingerprint,
    [property: Description("The number of animations of the moveable after the import.")] int Count,
    [property: Description("Whether the import replaced an animation (true) or added one at the end (false).")] bool Replaced,
    [property: Description(WadAnimationImportTexts.Format)] string Format,
    [property: Description(WadAnimationImportTexts.HasProperties)] bool PropertiesFromFile,
    [property: Description("The animation of the file that was imported.")] FileAnimationSummary Source,
    [property: Description(
        "What may need a fix, in words: a next animation, a state change or a next frame that names an animation or a frame the moveable does not have (set them with "
        + "animation.setProperties or in the animation editor), and what could not be read from the file. Empty when nothing needs a fix.")] IReadOnlyList<string> Warnings) : WadEditAnswer;

/// <summary>The descriptions that the arguments and the answers of the animation import share.</summary>
internal static class WadAnimationImportTexts
{
    public const string Path =
        "The full path of the animation file: .gltf, .glb, .fbx or .dae, a model whose node animations the 3D importer reads (one channel per mesh, the meshes being the bones), .anim, the XML that "
        + "the animation editor exports, or .trw, an animation of WadMerger.";

    public const string Preset =
        "For a model file, the name of an animation preset of the 3D importer, which sets the axes and the scale: \"Model of WadTool, normal scale\" or \"Model of WadTool, original TR scale\" for "
        + "what model.export wrote, also after an edit in a 3D program, \"3dsmax COLLADA\" or \"3dsmax Filmbox (FBX)\"; without it the preset that the user used last, or one that fits the format. "
        + "Other files ignore it.";

    public const string Format = "The kind of the file: model (.gltf, .glb, .fbx, .dae), xml (.anim) or trw (.trw).";

    public const string HasProperties =
        "Whether the file carries the parameters of the animation (frame rate, state, next animation and frame, velocities, state changes and commands), as .anim and .trw files do. "
        + "A model file carries only the key frames: its animations play one key frame per game frame.";
}
