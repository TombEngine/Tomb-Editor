#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData.Analysis.WadValidation;

namespace WadTool.Commands;

/// <summary>How <c>animation.resample</c> makes new key frames.</summary>
public enum AnimationResampling
{
    /// <summary>The animation becomes longer by a factor.</summary>
    Stretch,

    /// <summary>The animation gets a key frame for every game frame and keeps its length.</summary>
    EveryGameFrame
}

/// <summary>What <c>animation.setBoundingBoxes</c> does.</summary>
public enum BoundingBoxAction
{
    /// <summary>The box around the meshes in the pose of the key frame.</summary>
    Calculate,

    /// <summary>One given box.</summary>
    Set,

    /// <summary>Every side moves out or in.</summary>
    Grow,

    /// <summary>No box.</summary>
    Clear
}

/// <summary>The arguments of <c>animation.resample</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="Index">The index of the animation.</param>
/// <param name="Mode">How the new key frames are made.</param>
/// <param name="Multiplier">The factor of the length.</param>
/// <param name="Fingerprint">The fingerprint of the animation list of the moveable.</param>
/// <param name="FramesFingerprint">The fingerprint of the key frames.</param>
public sealed record ResampleAnimationArguments(
    [property: Description("The moveable of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The index of the animation.")] int Index,
    [property: Description("stretch: multiplier - 1 blended key frames go between every two key frames and the frame rate stays, so the animation plays slower. everyGameFrame: the frame rate becomes 1 with a blended key frame for every game frame, so the animation plays as before.")] AnimationResampling Mode,
    [property: Description("The factor of the length for stretch, 2 or more; not for everyGameFrame.")] int? Multiplier = null,
    [property: Description(KeyFrameTexts.Fingerprint)] string? Fingerprint = null,
    [property: Description(KeyFrameTexts.FramesFingerprintArgument)] string? FramesFingerprint = null);

/// <summary>The arguments of <c>animation.mirror</c> and <c>animation.reverse</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="Index">The index of the animation.</param>
/// <param name="First">The first key frame.</param>
/// <param name="Last">The last key frame.</param>
/// <param name="Fingerprint">The fingerprint of the animation list of the moveable.</param>
/// <param name="FramesFingerprint">The fingerprint of the key frames.</param>
public sealed record KeyFrameRangeArguments(
    [property: Description("The moveable of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The index of the animation.")] int Index,
    [property: Description(KeyFrameTexts.First)] int? First = null,
    [property: Description(KeyFrameTexts.Last)] int? Last = null,
    [property: Description(KeyFrameTexts.Fingerprint)] string? Fingerprint = null,
    [property: Description(KeyFrameTexts.FramesFingerprintArgument)] string? FramesFingerprint = null);

/// <summary>The arguments of <c>animation.split</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="Index">The index of the animation.</param>
/// <param name="Frame">The key frame of the split.</param>
/// <param name="Name">The name of the second part.</param>
/// <param name="Link">Whether the first part leads to the second one.</param>
/// <param name="Fingerprint">The fingerprint of the animation list of the moveable.</param>
/// <param name="FramesFingerprint">The fingerprint of the key frames.</param>
public sealed record SplitAnimationArguments(
    [property: Description("The moveable of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The index of the animation, which becomes the first part.")] int Index,
    [property: Description("The index of the key frame of the split, neither the first nor the last one: the first part ends with it and the second part starts with it.")] int Frame,
    [property: Description("The name of the second part. Left out, the name of the animation with \" - splitted\" after it, as the animation editor names it.")] string? Name = null,
    [property: Description("Whether the first part gets the second one as its next animation, so the two play as the animation did. true by default; false keeps the next animation of the first part, as the animation editor does.")] bool Link = true,
    [property: Description(KeyFrameTexts.Fingerprint)] string? Fingerprint = null,
    [property: Description(KeyFrameTexts.FramesFingerprintArgument)] string? FramesFingerprint = null);

/// <summary>What <c>animation.split</c> answers.</summary>
/// <param name="First">The first part.</param>
/// <param name="Second">The second part.</param>
/// <param name="Fingerprint">The fingerprint of the animation list after the change.</param>
/// <param name="Count">The number of animations of the moveable.</param>
public sealed record SplitAnimationResult(
    [property: Description("The first part, at the index of the animation.")] AnimationSummary First,
    [property: Description("The second part, at the end of the list.")] AnimationSummary Second,
    [property: Description("The fingerprint of the animation list of the moveable after the change, for the next command.")] string Fingerprint,
    [property: Description("The number of animations of the moveable after the change.")] int Count) : WadEditAnswer;

/// <summary>The arguments of <c>animation.fix</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="Indices">The indices of the animations, or <see langword="null"/> for all.</param>
/// <param name="Fixes">What to repair, or <see langword="null"/> for everything but the names.</param>
/// <param name="Fingerprint">The fingerprint of the animation list of the moveable.</param>
public sealed record FixAnimationsArguments(
    [property: Description("The moveable of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The indices of the animations to repair. Left out, every animation of the moveable.")] IReadOnlyList<int>? Indices = null,
    [property: Description(
        "What to repair. endFrame: an end frame past the key frames moves to the last game frame. nextAnimation: a next animation that does not exist becomes one that does. nextFrame: a next frame "
        + "past the end of the next animation moves to its end frame. stateChangeRanges: the frames of a state change past the animation are cut at its last frame. stateChangeNextAnimation: a next "
        + "animation of a state change that does not exist becomes the last one. stateChangeNextFrame: a next frame of a state change past the end of its next animation moves to the end frame. name: the "
        + "name becomes the one of the catalog of the game version, broken or not. Left out, everything but name.")] IReadOnlyList<WadAnimationFix>? Fixes = null,
    [property: Description("The fingerprint that animations.list answered for the moveable. With it the command is refused when the animations changed since.")] string? Fingerprint = null);

/// <summary>What <c>animation.fix</c> answers.</summary>
/// <param name="Changed">The indices of the animations that were repaired.</param>
/// <param name="Fingerprint">The fingerprint of the animation list after the change.</param>
public sealed record FixAnimationsResult(
    [property: Description("The indices of the animations that were repaired; empty when nothing was broken, and there is no undo step then.")] IReadOnlyList<int> Changed,
    [property: Description("The fingerprint of the animation list of the moveable after the change, for the next command.")] string Fingerprint) : WadEditAnswer;

/// <summary>The arguments of <c>animation.setBoundingBoxes</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="Action">What happens to the boxes.</param>
/// <param name="Index">The index of the animation, or <see langword="null"/> for all.</param>
/// <param name="First">The first key frame.</param>
/// <param name="Last">The last key frame.</param>
/// <param name="Bones">The bones whose meshes count for a calculated box.</param>
/// <param name="Box">The box to set.</param>
/// <param name="GrowBy">The distance that the sides move out.</param>
/// <param name="Fingerprint">The fingerprint of the animation list of the moveable.</param>
/// <param name="FramesFingerprint">The fingerprint of the key frames.</param>
public sealed record SetBoundingBoxesArguments(
    [property: Description("The moveable of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("calculate: the smallest box around the meshes in the pose of each key frame, as the animation editor calculates it (with the meshes of the skin object where the moveable has one, as Lara). set: the box of the argument box for every key frame. grow: every side moves out by growBy, or in when it is negative. clear: an empty box, without collision.")] BoundingBoxAction Action,
    [property: Description("The index of the animation. Left out, every animation of the moveable.")] int? Index = null,
    [property: Description(KeyFrameTexts.First + " Only with index.")] int? First = null,
    [property: Description(KeyFrameTexts.Last + " Only with index.")] int? Last = null,
    [property: Description("For calculate, the bones whose meshes the box encloses, by index (for example without the weapon in a hand). Left out, every bone.")] IReadOnlyList<int>? Bones = null,
    [property: Description("For set, the box.")] KeyFrameBox? Box = null,
    [property: Description("For grow, the distance that the two sides of each axis move out, in world units; negative numbers shrink. A box that would turn inside out stays as it is.")] KeyFrameOffset? GrowBy = null,
    [property: Description("The fingerprint that animations.list answered for the moveable. With it the command is refused when the animations changed since.")] string? Fingerprint = null,
    [property: Description(KeyFrameTexts.FramesFingerprintArgument + " Only with index.")] string? FramesFingerprint = null);

/// <summary>What <c>animation.setBoundingBoxes</c> answers.</summary>
/// <param name="Changed">Whether a box changed.</param>
/// <param name="Animations">The number of animations that the command went over.</param>
/// <param name="Fingerprint">The fingerprint of the animation list.</param>
/// <param name="FramesFingerprint">The fingerprint of the key frames of the animation.</param>
/// <param name="Enclosing">The box around the boxes of every key frame of the animations.</param>
public sealed record SetBoundingBoxesResult(
    [property: Description("Whether a box changed; false means that every box already was as asked, and there is no undo step.")] bool Changed,
    [property: Description("The number of animations that the command went over.")] int Animations,
    [property: Description("The fingerprint of the animation list of the moveable, for the next command.")] string Fingerprint,
    [property: Description("The fingerprint of the key frames after the change when index named one animation, or null.")] string? FramesFingerprint,
    [property: Description("The box around the boxes of all key frames of the animations after the change, to check the size; animation.getFrames answers the box of each key frame. null without key frames.")] KeyFrameBox? Enclosing) : WadEditAnswer;

/// <summary>The arguments of <c>animation.export</c>.</summary>
/// <param name="Id">The moveable.</param>
/// <param name="Indices">The indices of the animations, or <see langword="null"/> for all.</param>
/// <param name="Path">The file for one animation.</param>
/// <param name="Folder">The folder for numbered files.</param>
/// <param name="Area">The wad of the moveable.</param>
/// <param name="Overwrite">Whether files that exist may be replaced.</param>
/// <param name="Fingerprint">The fingerprint of the animation list of the moveable.</param>
public sealed record ExportAnimationsArguments(
    [property: Description("The moveable that has the animations.")] WadObjectIdArgument Id,
    [property: Description("The indices of the animations to write. Left out, every animation, into folder.")] IReadOnlyList<int>? Indices = null,
    [property: Description("The full path of the .anim file for exactly one animation. Give either path or folder.")] string? Path = null,
    [property: Description("The full path of an existing folder, which gets one file per animation, named by the index with four digits and the name of the animation (0004_Walk.anim), as animation.importBatch reads them.")] string? Folder = null,
    [property: Description("The wad that holds the moveable: destination (the default) or source.")] string? Area = null,
    [property: Description("Whether files that exist are replaced. Without it the command is refused when one exists, and no file is written.")] bool Overwrite = false,
    [property: Description("The fingerprint that animations.list answered for the moveable. With it the command is refused when the animations changed since.")] string? Fingerprint = null);

/// <summary>One animation file, by the index of its animation.</summary>
/// <param name="Index">The index of the animation.</param>
/// <param name="File">The full path of the file.</param>
public sealed record AnimationFilePath(
    [property: Description("The index of the animation.")] int Index,
    [property: Description("The full path of the file.")] string File);

/// <summary>What <c>animation.export</c> answers.</summary>
/// <param name="Files">The files that were written.</param>
public sealed record ExportAnimationsResult(
    [property: Description("The files that were written, one per animation.")] IReadOnlyList<AnimationFilePath> Files);

/// <summary>The arguments of <c>animation.importBatch</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="Folder">The folder.</param>
/// <param name="FillMissing">Whether animations are added up to the numbers of the files.</param>
/// <param name="Fingerprint">The fingerprint of the animation list of the moveable.</param>
public sealed record ImportAnimationBatchArguments(
    [property: Description("The moveable of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The full path of the folder. Its .anim files with a number in their name are read; the first number is the index of the animation that the file replaces.")] string Folder,
    [property: Description("Whether a file whose number is past the animations of the moveable is imported at its number, with animations of one key frame in the rest pose for the numbers between that have no file. Without it such a file is skipped.")] bool FillMissing = false,
    [property: Description("The fingerprint that animations.list answered for the moveable. With it the command is refused when the animations changed since.")] string? Fingerprint = null);

/// <summary>A file that a batch import left out.</summary>
/// <param name="File">The full path of the file.</param>
/// <param name="Reason">Why it was left out.</param>
public sealed record SkippedAnimationFile(
    [property: Description("The full path of the file.")] string File,
    [property: Description("Why the file was not imported, in words.")] string Reason);

/// <summary>What <c>animation.importBatch</c> answers.</summary>
/// <param name="Imported">The files that were imported.</param>
/// <param name="Skipped">The files that were not.</param>
/// <param name="Filled">The number of animations that were added without a file.</param>
/// <param name="Fingerprint">The fingerprint of the animation list after the import.</param>
/// <param name="Count">The number of animations of the moveable.</param>
/// <param name="Warnings">What may need a fix.</param>
/// <param name="MoreWarnings">The number of warnings that the answer leaves out.</param>
public sealed record ImportAnimationBatchResult(
    [property: Description("The files that were imported, with the index of the animation that each replaced or became. When it is empty, nothing changed and there is no undo step.")] IReadOnlyList<AnimationFilePath> Imported,
    [property: Description("The files that were not imported, with the reason of each.")] IReadOnlyList<SkippedAnimationFile> Skipped,
    [property: Description("The number of animations in the rest pose that were added for numbers without a file.")] int Filled,
    [property: Description("The fingerprint of the animation list of the moveable after the import, for the next command.")] string Fingerprint,
    [property: Description("The number of animations of the moveable after the import.")] int Count,
    [property: Description("What may need a fix, in words: next animations, state changes and next frames that name an animation or a frame that the moveable does not have. At most 100; animation.fix repairs them all.")] IReadOnlyList<string> Warnings,
    [property: Description("The number of further warnings that this answer leaves out.")] int MoreWarnings) : WadEditAnswer;
