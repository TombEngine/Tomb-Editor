#nullable enable

using System.Collections.Generic;
using System.ComponentModel;

namespace WadTool.Commands;

/// <summary>The position of the root of a moveable in a key frame.</summary>
/// <param name="X">The position to the side.</param>
/// <param name="Y">The height.</param>
/// <param name="Z">The position forward.</param>
public sealed record KeyFrameOffset(
    [property: Description("The position across the width, in world units (1024 per sector).")] float X,
    [property: Description("The height, in world units; a larger number is higher.")] float Y,
    [property: Description("The position along the depth, in world units.")] float Z);

/// <summary>The bounding box of a key frame, which the game collides with and lights the object by.</summary>
/// <param name="MinX">The smallest X.</param>
/// <param name="MaxX">The largest X.</param>
/// <param name="Top">The highest side.</param>
/// <param name="Bottom">The lowest side.</param>
/// <param name="MinZ">The smallest Z.</param>
/// <param name="MaxZ">The largest Z.</param>
public sealed record KeyFrameBox(
    [property: Description("The smallest X, in world units.")] float MinX,
    [property: Description("The largest X, in world units.")] float MaxX,
    [property: Description("The height of the top, in world units; a larger number is higher, so it is not below bottom.")] float Top,
    [property: Description("The height of the bottom, in world units.")] float Bottom,
    [property: Description("The smallest Z, in world units.")] float MinZ,
    [property: Description("The largest Z, in world units.")] float MaxZ);

/// <summary>The rotation of one bone in a key frame.</summary>
/// <param name="Bone">The index of the bone.</param>
/// <param name="X">The pitch.</param>
/// <param name="Y">The yaw.</param>
/// <param name="Z">The roll.</param>
public sealed record BoneRotation(
    [property: Description("The index of the bone, as object.get lists the bones.")] int Bone,
    [property: Description("The rotation around the X axis (pitch), in degrees.")] float X,
    [property: Description("The rotation around the Y axis (yaw), in degrees.")] float Y,
    [property: Description("The rotation around the Z axis (roll), in degrees. The bone turns by yaw, then pitch, then roll, relative to its parent bone.")] float Z);

/// <summary>One key frame, in the shape that is read and written.</summary>
/// <param name="Frame">The index of the key frame.</param>
/// <param name="Offset">The position of the root, or <see langword="null"/> to keep it.</param>
/// <param name="BoundingBox">The bounding box, or <see langword="null"/> to keep it.</param>
/// <param name="Rotations">The rotations of bones, or <see langword="null"/> to keep them.</param>
public sealed record KeyFrameValues(
    [property: Description("The index of the key frame, from 0. animation.setFrames needs it; animation.insertFrames ignores it, because the new key frames go to their place in the order of the list.")] int? Frame = null,
    [property: Description("The position of the root bone. Left out in an edit, it stays.")] KeyFrameOffset? Offset = null,
    [property: Description("The bounding box. Left out in an edit, it stays; animation.setBoundingBoxes calculates boxes from the meshes.")] KeyFrameBox? BoundingBox = null,
    [property: Description("The rotations of the bones. An edit names only the bones to turn; the others stay. A rotation is stored from 0 up to 360 degrees, and a value in that range is stored exactly.")] IReadOnlyList<BoneRotation>? Rotations = null);

/// <summary>The arguments of <c>animation.getFrames</c>.</summary>
/// <param name="Id">The moveable.</param>
/// <param name="Index">The index of the animation.</param>
/// <param name="Area">The wad of the moveable.</param>
/// <param name="Offset">The index of the first key frame.</param>
/// <param name="Limit">The most key frames to answer.</param>
/// <param name="Bones">The bones to answer, or <see langword="null"/> for all.</param>
public sealed record GetKeyFramesArguments(
    [property: Description("The moveable that has the animation.")] WadObjectIdArgument Id,
    [property: Description("The index of the animation, as animations.list gave it.")] int Index,
    [property: Description("The wad that holds the moveable: destination (the default) or source.")] string? Area = null,
    [property: Description("The index of the first key frame to answer. 0 by default.")] int Offset = 0,
    [property: Description("The most key frames to answer, from 1 to 100. 10 by default. An answer also holds at most 1000 bone rotations, so with many bones it has fewer key frames; remaining says how many are left.")] int Limit = KeyFrameAnswers.DefaultLimit,
    [property: Description("The bones whose rotations are answered, by index. Left out, every bone; an empty list answers the offsets and the boxes alone.")] IReadOnlyList<int>? Bones = null);

/// <summary>What <c>animation.getFrames</c> answers.</summary>
/// <param name="Area">The wad of the moveable.</param>
/// <param name="Id">The moveable.</param>
/// <param name="Index">The index of the animation.</param>
/// <param name="FrameRate">The game frames per key frame.</param>
/// <param name="Total">The number of key frames of the animation.</param>
/// <param name="Offset">The index of the first key frame of the page.</param>
/// <param name="Remaining">The number of key frames after the page.</param>
/// <param name="Fingerprint">The fingerprint of the animation list.</param>
/// <param name="FramesFingerprint">The fingerprint of the key frames.</param>
/// <param name="Frames">The key frames of the page.</param>
public sealed record KeyFramePage(
    [property: Description("The wad of the moveable: destination or source.")] string Area,
    [property: Description("The moveable.")] WadObjectIdArgument Id,
    [property: Description("The index of the animation.")] int Index,
    [property: Description("The number of game frames per key frame: key frame n shows at game frame n * frameRate.")] int FrameRate,
    [property: Description("The number of key frames of the animation.")] int Total,
    [property: Description("The index of the first key frame of this page.")] int Offset,
    [property: Description("The number of key frames after this page; ask again with offset set to offset plus the number of key frames answered to read them.")] int Remaining,
    [property: Description("The fingerprint of the animation list of the moveable, as animations.list answers it.")] string Fingerprint,
    [property: Description(KeyFrameTexts.FramesFingerprint)] string FramesFingerprint,
    [property: Description("The key frames of this page, in the shape that animation.setFrames takes.")] IReadOnlyList<KeyFrameValues> Frames);

/// <summary>The arguments of <c>animation.setFrames</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="Index">The index of the animation.</param>
/// <param name="Frames">The key frames and their new values.</param>
/// <param name="Fingerprint">The fingerprint of the animation list of the moveable.</param>
/// <param name="FramesFingerprint">The fingerprint of the key frames.</param>
public sealed record SetKeyFramesArguments(
    [property: Description("The moveable of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The index of the animation.")] int Index,
    [property: Description("The key frames to change, each with its index (frame) and the values that change.")] IReadOnlyList<KeyFrameValues> Frames,
    [property: Description(KeyFrameTexts.Fingerprint)] string? Fingerprint = null,
    [property: Description(KeyFrameTexts.FramesFingerprintArgument)] string? FramesFingerprint = null);

/// <summary>The key frames that <c>animation.insertFrames</c> copies.</summary>
/// <param name="Id">The moveable.</param>
/// <param name="Index">The index of the animation.</param>
/// <param name="First">The first key frame.</param>
/// <param name="Last">The last key frame.</param>
/// <param name="Area">The wad of the moveable.</param>
public sealed record KeyFrameSourceArgument(
    [property: Description("The moveable that has the animation, which has as many bones as the moveable that gets the key frames.")] WadObjectIdArgument Id,
    [property: Description("The index of the animation.")] int Index,
    [property: Description(KeyFrameTexts.First)] int? First = null,
    [property: Description(KeyFrameTexts.Last)] int? Last = null,
    [property: Description("The wad that holds the moveable: destination (the default) or source.")] string? Area = null);

/// <summary>The arguments of <c>animation.insertFrames</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="Index">The index of the animation.</param>
/// <param name="At">The index that the first new key frame gets.</param>
/// <param name="Count">The number of copies of the key frame before the place.</param>
/// <param name="Frames">The values of the new key frames.</param>
/// <param name="CopyFrom">The key frames to copy.</param>
/// <param name="Fingerprint">The fingerprint of the animation list of the moveable.</param>
/// <param name="FramesFingerprint">The fingerprint of the key frames.</param>
public sealed record InsertKeyFramesArguments(
    [property: Description("The moveable of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The index of the animation.")] int Index,
    [property: Description("The index that the first new key frame gets; the key frames from there on move back. Left out, the new key frames go to the end.")] int? At = null,
    [property: Description("Insert this number of copies of the key frame before the place (the one after it at the start). Give exactly one of count, frames and copyFrom.")] int? Count = null,
    [property: Description("Insert key frames with these values, in the order of the list. What a key frame leaves out is copied from the key frame before the place (the one after it at the start), or is the rest pose in an animation without key frames.")] IReadOnlyList<KeyFrameValues>? Frames = null,
    [property: Description("Insert copies of key frames of this or another animation, of either wad.")] KeyFrameSourceArgument? CopyFrom = null,
    [property: Description(KeyFrameTexts.Fingerprint)] string? Fingerprint = null,
    [property: Description(KeyFrameTexts.FramesFingerprintArgument)] string? FramesFingerprint = null);

/// <summary>The arguments of <c>animation.deleteFrames</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="Index">The index of the animation.</param>
/// <param name="First">The first key frame to delete.</param>
/// <param name="Last">The last key frame to delete.</param>
/// <param name="EveryNth">The distance between two deleted key frames.</param>
/// <param name="Fingerprint">The fingerprint of the animation list of the moveable.</param>
/// <param name="FramesFingerprint">The fingerprint of the key frames.</param>
public sealed record DeleteKeyFramesArguments(
    [property: Description("The moveable of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The index of the animation.")] int Index,
    [property: Description("The index of the first key frame to delete. Give either first or everyNth.")] int? First = null,
    [property: Description("The index of the last key frame to delete. Left out, only first is deleted.")] int? Last = null,
    [property: Description("Delete the last key frame and every nth key frame before it (2 or more), as Delete every nth frame of the animation editor does; the frame rate stays, so the animation plays faster.")] int? EveryNth = null,
    [property: Description(KeyFrameTexts.Fingerprint)] string? Fingerprint = null,
    [property: Description(KeyFrameTexts.FramesFingerprintArgument)] string? FramesFingerprint = null);

/// <summary>The arguments of <c>animation.interpolateFrames</c>.</summary>
/// <param name="Id">The moveable of the destination wad.</param>
/// <param name="Index">The index of the animation.</param>
/// <param name="First">The key frame that the blend starts from.</param>
/// <param name="Last">The key frame that the blend ends at.</param>
/// <param name="Count">The number of blended key frames.</param>
/// <param name="Fingerprint">The fingerprint of the animation list of the moveable.</param>
/// <param name="FramesFingerprint">The fingerprint of the key frames.</param>
public sealed record InterpolateKeyFramesArguments(
    [property: Description("The moveable of the destination wad.")] WadObjectIdArgument Id,
    [property: Description("The index of the animation.")] int Index,
    [property: Description("The index of the key frame that the blend starts from; it stays.")] int First,
    [property: Description("The index of the key frame that the blend ends at; it stays, and the key frames between the two are replaced. To close a loop, give the last key frame as first and 0 here: the blended key frames go to the end.")] int Last,
    [property: Description("The number of blended key frames between the two; 0 only removes the ones between.")] int Count,
    [property: Description(KeyFrameTexts.Fingerprint)] string? Fingerprint = null,
    [property: Description(KeyFrameTexts.FramesFingerprintArgument)] string? FramesFingerprint = null);

/// <summary>What the commands that change the key frames of one animation answer.</summary>
/// <param name="Animation">The animation after the change.</param>
/// <param name="Fingerprint">The fingerprint of the animation list after the change.</param>
/// <param name="FramesFingerprint">The fingerprint of the key frames after the change.</param>
/// <param name="Changed">Whether something changed.</param>
/// <param name="Warnings">What may need a fix.</param>
public sealed record KeyFrameEditResult(
    [property: Description("The animation after the change, with its numbers of key frames and game frames and its end frame.")] AnimationSummary Animation,
    [property: Description("The fingerprint of the animation list of the moveable after the change, for the next command.")] string Fingerprint,
    [property: Description(KeyFrameTexts.FramesFingerprint)] string FramesFingerprint,
    [property: Description("Whether something changed; false means that the wad already was as asked, and there is no undo step.")] bool Changed,
    [property: Description("What may need a look or a fix, in words; empty when nothing does.")] IReadOnlyList<string> Warnings) : WadEditAnswer;

/// <summary>The descriptions that the arguments and the answers of the key frame commands share.</summary>
internal static class KeyFrameTexts
{
    public const string Fingerprint =
        "The fingerprint that animations.list answered for the moveable. With it the command is refused when the animations changed since, because the index may name another animation.";

    public const string FramesFingerprintArgument =
        "The framesFingerprint that animation.getFrames or an edit answered for the animation. With it the command is refused when the key frames changed since.";

    public const string FramesFingerprint =
        "The fingerprint of the key frames of the animation and its frame rate, which the edits of the key frames take to check that nothing changed since.";

    public const string First = "The index of the first key frame. Left out, the first one of the animation.";
    public const string Last = "The index of the last key frame, which is included. Left out, the last one of the animation.";
}
