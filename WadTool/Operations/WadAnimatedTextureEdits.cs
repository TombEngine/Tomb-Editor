#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Texturing;
using TombLib.Utils;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>The values of an animated texture set that a command writes; a <see langword="null"/> member keeps the value.</summary>
/// <param name="Name">The name; empty for none.</param>
/// <param name="Type">The kind of animation.</param>
/// <param name="Fps">The speed of a frame animation.</param>
/// <param name="UvRotate">The speed of the UV rotation in the legacy engines.</param>
/// <param name="TenUvRotateDirection">The direction of the UV rotation in Tomb Engine.</param>
/// <param name="TenUvRotateSpeed">The speed of the UV rotation in Tomb Engine.</param>
/// <param name="Frames">The frames, which replace all frames.</param>
internal sealed record AnimatedSetChange(
    string? Name,
    AnimatedTextureAnimationType? Type,
    float? Fps,
    int? UvRotate,
    float? TenUvRotateDirection,
    float? TenUvRotateSpeed,
    IReadOnlyList<AnimatedTextureFrame>? Frames);

/// <summary>The animated texture sets of a wad as the commands name and change them, within the limits of the animated texture window (<see cref="AnimatedTextureLimits"/>).</summary>
internal static class WadAnimatedTextureEdits
{
    /// <summary>Computes the fingerprint of the animated texture sets of a wad.</summary>
    /// <param name="wad">The wad.</param>
    /// <returns>Sixteen hexadecimal digits.</returns>
    public static string Fingerprint(Wad2 wad)
    {
        var text = new StringBuilder();

        foreach (var set in wad.AnimatedTextureSets)
        {
            _ = text.Append(set.Name).Append('\n')
                .Append(CultureInfo.InvariantCulture, $"{set.AnimationType};{set.Fps:R};{set.UvRotate};{set.TenUvRotateDirection:R};{set.TenUvRotateSpeed:R};{set.Frames.Count}\n");

            foreach (var frame in set.Frames)
            {
                if (frame.Texture is WadTexture texture)
                    _ = text.Append(CultureInfo.InvariantCulture, $"{texture.Hash.HashLow:x16}{texture.Hash.HashHigh:x16}");

                foreach (var corner in new[] { frame.TexCoord0, frame.TexCoord1, frame.TexCoord2, frame.TexCoord3 })
                    _ = text.Append(CultureInfo.InvariantCulture, $";{corner.X:R};{corner.Y:R}");

                _ = text.Append(CultureInfo.InvariantCulture, $";{frame.Repeat}\n");
            }
        }

        return WadObjectEdits.Fingerprint(text.ToString());
    }

    /// <summary>Checks a fingerprint that a command was given.</summary>
    /// <param name="wad">The wad.</param>
    /// <param name="fingerprint">The fingerprint, or <see langword="null"/> when the command was given none.</param>
    /// <exception cref="InvalidOperationException">The sets changed since the fingerprint was taken.</exception>
    public static void RequireFingerprint(Wad2 wad, string? fingerprint)
    {
        if (fingerprint is not null && !string.Equals(fingerprint, Fingerprint(wad), StringComparison.Ordinal))
            throw new InvalidOperationException("The animated texture sets of the wad changed since they were listed: list them again with animatedSets.list.");
    }

    /// <summary>Checks the index of a set.</summary>
    /// <param name="sets">The sets.</param>
    /// <param name="index">The index.</param>
    /// <returns>The set.</returns>
    /// <exception cref="ArgumentException">There is no such set.</exception>
    public static AnimatedTextureSet RequireSet(IReadOnlyList<AnimatedTextureSet> sets, int index)
        => index >= 0 && index < sets.Count ? sets[index] : throw new ArgumentException("The wad has no animated texture set " + index + "; it has " + sets.Count + ".");

    /// <summary>Makes a frame.</summary>
    /// <param name="area">The texture area that the frame shows.</param>
    /// <param name="repeat">How many times it is shown in a row.</param>
    /// <returns>The frame.</returns>
    /// <exception cref="ArgumentException">The number of times is out of its range.</exception>
    public static AnimatedTextureFrame ToFrame(TextureArea area, int repeat)
    {
        AnimatedTextureLimits.RequireRepeat(repeat);

        return new AnimatedTextureFrame
        {
            Texture = area.Texture,
            TexCoord0 = area.TexCoord0,
            TexCoord1 = area.TexCoord1,
            TexCoord2 = area.TexCoord2,
            TexCoord3 = area.TexCoord3,
            Repeat = repeat
        };
    }

    /// <summary>Makes a copy of a set with other values.</summary>
    /// <param name="set">The set.</param>
    /// <param name="change">The values.</param>
    /// <param name="version">The game version of the wad, which plays only some kinds of sets.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentException">A value is not valid, or the game version does not play the kind.</exception>
    public static AnimatedTextureSet With(AnimatedTextureSet set, AnimatedSetChange change, TRVersion.Game version)
    {
        var copy = set.Clone();

        if (change.Type is { } type)
        {
            if (AnimatedTextureLimits.DescribeUnsupported(version, type) is { } reason)
                throw new ArgumentException("The game version of the wad (" + version + ") " + reason);

            copy.AnimationType = type;
        }

        if (change.Name is not null)
            copy.Name = change.Name.Length == 0 ? null : change.Name;

        if (change.Frames is { } frames)
        {
            AnimatedTextureLimits.RequireFrameCount(frames.Count);
            copy.Frames = [.. frames];
        }

        AnimatedTextureLimits.SetSpeeds(copy, change.Fps, change.UvRotate, change.TenUvRotateDirection, change.TenUvRotateSpeed);

        return copy;
    }

    /// <summary>Counts the faces of the meshes of a wad by the texture and the rectangle that they show.</summary>
    /// <param name="wad">The wad.</param>
    /// <returns>The number of faces of each rectangle, for <see cref="CountFaces"/>.</returns>
    public static IReadOnlyDictionary<(Texture?, RectangleInt2), int> CountFacesByArea(Wad2 wad)
    {
        var counts = new Dictionary<(Texture?, RectangleInt2), int>();

        foreach (var face in wad.MeshesUnique.SelectMany(static mesh => mesh.Polys))
        {
            var area = face.Texture;
            var shown = new AnimatedTextureFrame { TexCoord0 = area.TexCoord0, TexCoord1 = area.TexCoord1, TexCoord2 = area.TexCoord2, TexCoord3 = area.TexCoord3 }.Area;

            counts[(area.Texture, shown)] = counts.GetValueOrDefault((area.Texture, shown)) + 1;
        }

        return counts;
    }

    /// <summary>Counts the faces that show a frame of a set, so the set animates them.</summary>
    /// <param name="faces">The faces of the wad, as <see cref="CountFacesByArea"/> counted them.</param>
    /// <param name="set">The set.</param>
    /// <returns>The number of faces.</returns>
    public static int CountFaces(IReadOnlyDictionary<(Texture?, RectangleInt2), int> faces, AnimatedTextureSet set)
        => set.Frames.Select(static frame => (frame.Texture, frame.Area)).Distinct().Sum(area => faces.GetValueOrDefault(area));
}
