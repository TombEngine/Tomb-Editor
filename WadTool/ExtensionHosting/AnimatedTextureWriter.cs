#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Extensions.GameData;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Texturing;
using TombLib.Utils;
using TombLib.Wad;
using WadTool.Extensions;

namespace WadTool.ExtensionHosting;

/// <summary>
/// Makes the animated textures of extensions, with the limits of the animated textures window.
/// </summary>
/// <param name="wad">The wad, whose textures and animated textures are kept where nothing differs.</param>
internal sealed class AnimatedTextureWriter(Wad2 wad)
{
    private readonly WadMeshWriter _writer = new(default, 0, wad.MeshTexturesUnique);

    /// <summary>Makes the animated textures.</summary>
    /// <param name="textures">All of them.</param>
    /// <returns>The sets. One that the wad has already is not checked again, and the wad keeps what extensions do not see of it.</returns>
    /// <exception cref="ArgumentException">The wad cannot have one of them. The message says why.</exception>
    /// <exception cref="UnfitValueException">A frame is no part of its picture.</exception>
    public List<AnimatedTextureSet> Create(IReadOnlyList<WadAnimatedTexture> textures)
    {
        List<AnimatedTextureSet> left = [.. wad.AnimatedTextureSets];

        return
        [
            .. textures.Select(texture =>
            {
                AnimatedTextureSet set = Create(texture);
                int index = left.FindIndex(old => IsSame(old, set));

                if (index < 0)
                    return Check(set, texture);

                AnimatedTextureSet old = left[index];

                left.RemoveAt(index);

                return old;
            })
        ];
    }

    private AnimatedTextureSet Create(WadAnimatedTexture texture) => new()
    {
        AnimationType = AnimatedTextureKinds.FindType(texture.Kind) ?? throw new UnfitValueException(nameof(texture.Kind), texture.Kind),
        Name = texture.Name,
        Fps = texture.FramesPerSecond,
        UvRotate = texture.Rotation,
        TenUvRotateDirection = texture.Direction,
        TenUvRotateSpeed = texture.CyclesPerSecond,
        Frames =
        [
            .. texture.Frames.Select(frame => new AnimatedTextureFrame
            {
                Texture = _writer.GetTexture(frame.Picture),
                TexCoord0 = frame.Corner1,
                TexCoord1 = frame.Corner2,
                TexCoord2 = frame.Corner3,
                TexCoord3 = frame.Corner4,
                Repeat = frame.Repeat
            })
        ]
    };

    // An extension gets an empty text for no name, and equal pictures can be several textures.
    private static bool IsSame(AnimatedTextureSet old, AnimatedTextureSet set)
        => old.AnimationType == set.AnimationType
            && (old.Name ?? string.Empty) == set.Name
            && old.Fps.Equals(set.Fps)
            && old.UvRotate == set.UvRotate
            && old.TenUvRotateDirection.Equals(set.TenUvRotateDirection)
            && old.TenUvRotateSpeed.Equals(set.TenUvRotateSpeed)
            && old.Frames.Count == set.Frames.Count
            && old.Frames.Zip(set.Frames, static (first, second) => (WadTexture?)first.Texture == (WadTexture?)second.Texture && first.Repeat == second.Repeat && GetCorners(first).SequenceEqual(GetCorners(second))).All(static same => same);

    private AnimatedTextureSet Check(AnimatedTextureSet set, WadAnimatedTexture texture)
    {
        if (!EngineSpec.OfOrUnknown(wad.GameVersion).Textures.Plays(set.AnimationType))
            throw new UnfitValueException(nameof(texture.Kind), texture.Kind);

        AnimatedTextureLimits.RequireFrameCount(texture.Frames.Count);
        AnimatedTextureLimits.SetSpeeds(set, texture.FramesPerSecond, texture.Rotation, texture.Direction, texture.CyclesPerSecond);

        // The frame of the wad takes a number below 1 as 1.
        foreach (WadAnimatedFrame frame in texture.Frames)
            AnimatedTextureLimits.RequireRepeat(frame.Repeat);

        if (texture.Name.Length == 0)
            set.Name = null;

        foreach (AnimatedTextureFrame frame in set.Frames)
        {
            ImageC image = frame.Texture!.Image;

            foreach (Vector2 corner in GetCorners(frame))
            {
                if (!(corner.X >= 0 && corner.X <= image.Width && corner.Y >= 0 && corner.Y <= image.Height))
                    throw new UnfitValueException("Corner", corner);
            }

            if (frame.Area.Size.X <= 0 || frame.Area.Size.Y <= 0)
                throw new UnfitValueException("Size", frame.Area.Size);
        }

        return set;
    }

    private static Vector2[] GetCorners(AnimatedTextureFrame frame)
        => [frame.TexCoord0, frame.TexCoord1, frame.TexCoord2, frame.TexCoord3];
}
