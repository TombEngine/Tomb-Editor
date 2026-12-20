#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.LevelData;

namespace TombEditor.Commands.LevelInfo;

/// <summary>A level texture: an image file that the faces of the rooms take their textures from.</summary>
/// <param name="Index">The index of the texture.</param>
/// <param name="Name">The name of the texture.</param>
/// <param name="Path">The path of the image file.</param>
/// <param name="Loaded">Whether the image is loaded.</param>
/// <param name="Width">The width of the image, in pixels.</param>
/// <param name="Height">The height of the image, in pixels.</param>
/// <param name="Error">Why the image could not be loaded.</param>
public sealed record LevelTextureInfo(
    [property: Description("The index of the texture in the level textures, from 0: the id that sectors.get gives for a face.")] int Index,
    [property: Description("The name of the texture: its file name without the extension.")] string Name,
    [property: Description("The path of the image file as the level stores it, or null.")] string? Path,
    [property: Description("Whether the image is loaded.")] bool Loaded,
    [property: Description("The width of the image, in pixels; 0 when it is not loaded.")] int Width,
    [property: Description("The height of the image, in pixels; 0 when it is not loaded.")] int Height,
    [property: Description("Why the image could not be loaded, or null.")] string? Error);

/// <summary>A frame of an animated texture set.</summary>
/// <param name="Texture">The index of the level texture.</param>
/// <param name="Area">The rectangle of the frame.</param>
/// <param name="Repeat">How many times the frame is shown in a row.</param>
public sealed record AnimatedFrameInfo(
    [property: Description("The index of the level texture of the frame, or null when it is not one of the level textures.")] int? Texture,
    [property: Description("The rectangle of the frame in its texture, in pixels.")] TextureRect Area,
    [property: Description("How many times the frame is shown in a row, from 1.")] int Repeat);

/// <summary>An animated texture set: faces that show its first frame are animated through its frames.</summary>
/// <param name="Index">The index of the set.</param>
/// <param name="Name">The name of the set.</param>
/// <param name="Type">The kind of animation.</param>
/// <param name="Fps">The speed, in frames per second.</param>
/// <param name="UvRotate">The UV rotation speed of the legacy engines.</param>
/// <param name="TenUvRotateDirection">The direction of the UV rotation in Tomb Engine.</param>
/// <param name="TenUvRotateSpeed">The speed of the UV rotation in Tomb Engine.</param>
/// <param name="Frames">The frames.</param>
public sealed record AnimatedSetInfo(
    [property: Description("The index of the set in the animated texture sets, from 0.")] int Index,
    [property: Description("The name of the set, or null.")] string? Name,
    [property: Description("The kind of animation: frames, pFrames, uvRotate, riverRotate, halfRotate or video.")] AnimatedTextureAnimationType Type,
    [property: Description("The speed of a frame animation, in frames per second.")] float Fps,
    [property: Description("The UV rotation speed of a uvRotate set in the legacy engines.")] int UvRotate,
    [property: Description("The direction of the UV rotation of a uvRotate set in Tomb Engine, in degrees from -360 to 360, as the animated texture editor shows it.")] float TenUvRotateDirection,
    [property: Description("The speed of the UV rotation of a uvRotate set in Tomb Engine, from 0 to 120 as the animated texture editor shows it; 1 is the default speed and the scroll speed grows in proportion to it.")] float TenUvRotateSpeed,
    [property: Description("The frames, in the order in which they are shown.")] IReadOnlyList<AnimatedFrameInfo> Frames);

/// <summary>What <c>textures.list</c> answers.</summary>
/// <param name="Textures">The level textures.</param>
/// <param name="AnimatedSets">The animated texture sets.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record TextureListResult(
    [property: Description("The level textures, in the order of their indexes.")] IReadOnlyList<LevelTextureInfo> Textures,
    [property: Description("The animated texture sets, in the order of their indexes.")] IReadOnlyList<AnimatedSetInfo> AnimatedSets,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);
