#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData;

namespace WadTool.Commands;

/// <summary>The arguments of <c>animatedSets.list</c>.</summary>
/// <param name="Area">The wad.</param>
/// <param name="Offset">How many sets to skip.</param>
/// <param name="Limit">The most sets to answer.</param>
public sealed record ListAnimatedSetsArguments(
    [property: Description("The wad: destination (the default) or source.")] string? Area = null,
    [property: Description("How many sets to skip, from 0. For the next page, pass the offset of the previous answer plus the number of its sets.")] int Offset = 0,
    [property: Description("The most sets to answer, from 1 to 20; 10 by default.")] int Limit = 10);

/// <summary>A frame of an animated texture set, in the shape that is read and written.</summary>
/// <param name="Rectangle">The rectangle of the texture that the frame shows.</param>
/// <param name="Object">An object whose meshes use the texture.</param>
/// <param name="Texture">The index of the texture of that object.</param>
/// <param name="Repeat">How many times the frame is shown in a row.</param>
public sealed record AnimatedFrameValue(
    [property: Description("The rectangle of the texture that the frame shows. A face is animated when it shows the rectangle of one of the frames.")] PixelRectangle Rectangle,
    [property: Description("A moveable or static of the wad whose meshes use the texture of the frame. An edit needs it: a texture that no mesh uses is not saved with the wad. Null in an answer when no mesh uses the texture.")] WadObjectIdArgument? Object = null,
    [property: Description("The index of the texture in textures.list for that object, or null with object.")] int? Texture = null,
    [property: Description("How many times the frame is shown in a row, from 1 to 255.")] int Repeat = 1);

/// <summary>An animated texture set of a wad.</summary>
/// <param name="Index">The index of the set.</param>
/// <param name="Name">The name of the set.</param>
/// <param name="Type">The kind of animation.</param>
/// <param name="Fps">The speed of a frame animation.</param>
/// <param name="UvRotate">The speed of the UV rotation in the legacy engines.</param>
/// <param name="TenUvRotateDirection">The direction of the UV rotation in Tomb Engine.</param>
/// <param name="TenUvRotateSpeed">The speed of the UV rotation in Tomb Engine.</param>
/// <param name="Frames">The frames.</param>
/// <param name="Faces">The number of faces that show one of the frames.</param>
public sealed record AnimatedSetValues(
    [property: Description("The index of the set, which animatedSets.edit and animatedSets.remove take.")] int Index,
    [property: Description("The name of the set, or null.")] string? Name,
    [property: Description("The kind of animation: frames, pFrames, uvRotate, riverRotate, halfRotate or video.")] AnimatedTextureAnimationType Type,
    [property: Description("The speed of a frame animation, in frames per second.")] float Fps,
    [property: Description("The UV rotation speed of a uvRotate set in the legacy engines.")] int UvRotate,
    [property: Description("The direction of the UV rotation in Tomb Engine, in degrees.")] float TenUvRotateDirection,
    [property: Description("The speed of the UV rotation in Tomb Engine; 1 is the default.")] float TenUvRotateSpeed,
    [property: Description("The frames, in the order in which they are shown.")] IReadOnlyList<AnimatedFrameValue> Frames,
    [property: Description("The number of faces of the meshes of the wad that show the rectangle of one of the frames, so the set animates them; 0 means that the set does nothing yet.")] int Faces);

/// <summary>What <c>animatedSets.list</c> answers.</summary>
/// <param name="Area">The wad.</param>
/// <param name="Fingerprint">The fingerprint of the sets.</param>
/// <param name="Sets">The sets of the page.</param>
/// <param name="Total">The number of sets.</param>
/// <param name="Offset">The offset of the page.</param>
/// <param name="Remaining">The number of sets after the page.</param>
public sealed record AnimatedSetPage(
    [property: Description("The wad: destination or source.")] string Area,
    [property: Description("The fingerprint of all sets of the wad, which the commands that change them take.")] string Fingerprint,
    [property: Description("The sets of this page, in the order of their indices.")] IReadOnlyList<AnimatedSetValues> Sets,
    [property: Description("The number of sets of the wad.")] int Total,
    [property: Description("The index of the first set of this page.")] int Offset,
    [property: Description("The number of sets after this page; ask again with a larger offset to read them.")] int Remaining);

/// <summary>The arguments of <c>animatedSets.add</c>.</summary>
/// <param name="Frames">The frames.</param>
/// <param name="Name">The name.</param>
/// <param name="Type">The kind of animation.</param>
/// <param name="Fps">The speed of a frame animation.</param>
/// <param name="UvRotate">The speed of the UV rotation in the legacy engines.</param>
/// <param name="TenUvRotateDirection">The direction of the UV rotation in Tomb Engine.</param>
/// <param name="TenUvRotateSpeed">The speed of the UV rotation in Tomb Engine.</param>
/// <param name="Fingerprint">The fingerprint of the sets.</param>
public sealed record AddAnimatedSetArguments(
    [property: Description("The frames, in the order in which they are shown, from 1 to 256.")] IReadOnlyList<AnimatedFrameValue> Frames,
    [property: Description("The name of the set; without it the set has none.")] string? Name = null,
    [property: Description("The kind of animation: frames (the default), pFrames, uvRotate, riverRotate, halfRotate or video. One that the game version of the wad does not play is refused with the list of those it plays.")] AnimatedTextureAnimationType Type = AnimatedTextureAnimationType.Frames,
    [property: Description("The speed of a frame animation, above 0 and at most 120 frames per second; 16 by default.")] float? Fps = null,
    [property: Description("The UV rotation speed of a uvRotate set in the legacy engines, from -64 to 64.")] int? UvRotate = null,
    [property: Description("The direction of the UV rotation in Tomb Engine, from -360 to 360 degrees.")] float? TenUvRotateDirection = null,
    [property: Description("The speed of the UV rotation in Tomb Engine, from 0 to 120; 1 by default.")] float? TenUvRotateSpeed = null,
    [property: Description("The fingerprint that animatedSets.list answered. With it the command is refused when the sets changed since.")] string? Fingerprint = null);

/// <summary>The arguments of <c>animatedSets.edit</c>.</summary>
/// <param name="Index">The index of the set.</param>
/// <param name="Frames">The frames, which replace all frames.</param>
/// <param name="Name">The name.</param>
/// <param name="Type">The kind of animation.</param>
/// <param name="Fps">The speed of a frame animation.</param>
/// <param name="UvRotate">The speed of the UV rotation in the legacy engines.</param>
/// <param name="TenUvRotateDirection">The direction of the UV rotation in Tomb Engine.</param>
/// <param name="TenUvRotateSpeed">The speed of the UV rotation in Tomb Engine.</param>
/// <param name="Fingerprint">The fingerprint of the sets.</param>
public sealed record EditAnimatedSetArguments(
    [property: Description("The index of the set, as animatedSets.list gives it.")] int Index,
    [property: Description("The frames, from 1 to 256, which replace all frames of the set; without them the frames stay.")] IReadOnlyList<AnimatedFrameValue>? Frames = null,
    [property: Description("The name; empty removes it, and without it the name stays.")] string? Name = null,
    [property: Description("The kind of animation, as animatedSets.add takes it; without it the kind stays.")] AnimatedTextureAnimationType? Type = null,
    [property: Description("The speed of a frame animation, above 0 and at most 120 frames per second; without it the speed stays.")] float? Fps = null,
    [property: Description("The UV rotation speed in the legacy engines, from -64 to 64; without it the value stays.")] int? UvRotate = null,
    [property: Description("The direction of the UV rotation in Tomb Engine, from -360 to 360 degrees; without it the value stays.")] float? TenUvRotateDirection = null,
    [property: Description("The speed of the UV rotation in Tomb Engine, from 0 to 120; without it the value stays.")] float? TenUvRotateSpeed = null,
    [property: Description("The fingerprint that animatedSets.list answered. With it the command is refused when the sets changed since, because the index may name another set.")] string? Fingerprint = null);

/// <summary>The arguments of <c>animatedSets.remove</c>.</summary>
/// <param name="Indices">The indices of the sets.</param>
/// <param name="Fingerprint">The fingerprint of the sets.</param>
public sealed record RemoveAnimatedSetsArguments(
    [property: Description("The indices of the sets to remove, as animatedSets.list gives them.")] IReadOnlyList<int> Indices,
    [property: Description("The fingerprint that animatedSets.list answered. With it the command is refused when the sets changed since, because the indices may name other sets.")] string? Fingerprint = null);

/// <summary>What the commands that change the animated texture sets answer.</summary>
/// <param name="Changed">Whether something changed.</param>
/// <param name="Set">The set that was added or edited.</param>
/// <param name="Total">The number of sets.</param>
/// <param name="Fingerprint">The new fingerprint of the sets.</param>
public sealed record AnimatedSetEditResult(
    [property: Description("Whether something changed; false when the set had the values already, and then there is no undo step.")] bool Changed,
    [property: Description("The set that was added or edited, as it is now; null after animatedSets.remove.")] AnimatedSetValues? Set,
    [property: Description("The number of sets of the wad after the change.")] int Total,
    [property: Description("The fingerprint of the sets after the change, for the next command.")] string Fingerprint) : WadEditAnswer;
