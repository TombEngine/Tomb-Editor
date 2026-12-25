#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.GeometryIO;

namespace TombLib.Wad.AnimationFiles;

/// <summary>The kinds of file that animations are read from.</summary>
public enum AnimationFileFormat
{
    /// <summary>The XML of the animation editor (<c>.anim</c>): one animation with its parameters.</summary>
    Xml,

    /// <summary>The animation format of WadMerger (<c>.trw</c>): one animation with its parameters.</summary>
    Trw,

    /// <summary>A model file that the 3D importer reads (FBX, COLLADA, glTF): any number of animations, key frames only.</summary>
    Model
}

/// <summary>The animations of a file.</summary>
/// <param name="Format">The kind of the file.</param>
/// <param name="Animations">The animations, in the order of their indices.</param>
/// <param name="Warnings">What was read with loss, in words.</param>
public sealed record AnimationFileContents(AnimationFileFormat Format, IReadOnlyList<AnimationFileEntry> Animations, IReadOnlyList<string> Warnings);

/// <summary>
/// Reads the animations of the files that the animation editor imports, without a dialog: the XML of the editor, the TRW of WadMerger and the model files of the 3D importer, and chooses one
/// animation of a file by its index or its name instead of asking.
/// </summary>
public static class AnimationFile
{
    private const string XmlExtension = "anim";
    private const string TrwExtension = "trw";

    /// <summary>Finds the kind of a file by its extension, among the formats that the animation editor imports (<see cref="BaseGeometryImporter.AnimationFileExtensions"/>).</summary>
    /// <param name="path">The file.</param>
    /// <returns>The kind.</returns>
    /// <exception cref="ArgumentException">The extension is not of a file that animations are imported from.</exception>
    public static AnimationFileFormat GetFormat(string path)
    {
        string extension = Path.GetExtension(path).TrimStart('.');
        var formats = BaseGeometryImporter.AnimationFileExtensions;

        if (!formats.Any(format => format.Extensions.Any(candidate => string.Equals(candidate, extension, StringComparison.OrdinalIgnoreCase))))
        {
            throw new ArgumentException(
                "Animations are not imported from ." + extension + " files; they are imported from " + string.Join(", ", formats.SelectMany(static format => format.Extensions).Select(static candidate => "." + candidate)) + ".");
        }

        if (string.Equals(extension, XmlExtension, StringComparison.OrdinalIgnoreCase))
            return AnimationFileFormat.Xml;

        return string.Equals(extension, TrwExtension, StringComparison.OrdinalIgnoreCase) ? AnimationFileFormat.Trw : AnimationFileFormat.Model;
    }

    /// <summary>Reads the animations of a file.</summary>
    /// <param name="path">The file.</param>
    /// <param name="modelSettings">The settings of the 3D importer for a model file, one of the animation presets; the animations are read whatever the settings say.</param>
    /// <param name="index">The index that the animation will have in its moveable: the next animations of a TRW file are relative to it.</param>
    /// <returns>The animations; a file of the editor or of WadMerger has one.</returns>
    /// <exception cref="ArgumentException">The extension is not of a file that animations are imported from.</exception>
    /// <exception cref="InvalidDataException">The file is not of its kind, or a model file has no animation that the importer could read.</exception>
    /// <remarks>Other failures of the file system and of the 3D importer come out as they are.</remarks>
    public static AnimationFileContents Read(string path, IOGeometrySettings modelSettings, int index)
    {
        var format = GetFormat(path);

        switch (format)
        {
            case AnimationFileFormat.Xml:
            {
                using var reader = new StreamReader(path);
                var animation = AnimationXmlReader.Read(reader);

                return new(format, [new(0, animation.Name, animation, true)], []);
            }
            case AnimationFileFormat.Trw:
            {
                using var stream = File.OpenRead(path);
                var read = TrwAnimationReader.Read(stream, index);

                // A TRW file has no name for its animation.
                var entry = new AnimationFileEntry(0, Path.GetFileNameWithoutExtension(path), read.Animation, true);

                return new(format, [entry], read.StateChangesDropped ? ["The state changes of the TRW file could not be read; the animation has none."] : []);
            }
            default:
                return new(format, ReadModel(path, modelSettings), []);
        }
    }

    /// <summary>Converts an animation that the 3D importer read into a wad animation: its key frames, at a frame rate of one, ending at its last key frame.</summary>
    /// <param name="animation">The animation of the importer.</param>
    /// <returns>The wad animation.</returns>
    public static WadAnimation FromModel(IOAnimation animation)
    {
        var result = new WadAnimation { Name = animation.Name };

        foreach (var frame in animation.Frames)
        {
            var keyFrame = new WadKeyFrame { Offset = frame.Offset };

            foreach (var angle in frame.Angles)
                keyFrame.Angles.Add(new WadKeyFrameRotation { Rotations = angle });

            result.KeyFrames.Add(keyFrame);
        }

        result.EndFrame = (ushort)Math.Max(animation.Frames.Count - 1, 0);

        return result;
    }

    /// <summary>Chooses one animation of a file, by its index or its name.</summary>
    /// <param name="contents">The animations of the file.</param>
    /// <param name="index">The index of the animation in the file, or <see langword="null"/>.</param>
    /// <param name="name">The name of the animation in the file (any case), or <see langword="null"/>.</param>
    /// <returns>The animation; without an index and a name, the only animation of the file.</returns>
    /// <exception cref="ArgumentException">Both are given, none names an animation, the name is shared, or neither is given while the file has several animations. The message lists them.</exception>
    public static AnimationFileEntry Choose(AnimationFileContents contents, int? index, string? name)
    {
        var animations = contents.Animations;

        if (index is not null && name is not null)
            throw new ArgumentException("Choose the animation of the file by its index or by its name, not both.");

        if (index is { } number)
        {
            if (number < 0 || number >= animations.Count)
                throw new ArgumentException("The file has no animation " + number + ". " + List(animations));

            return animations[number];
        }

        if (name is not null)
        {
            var named = animations.Where(entry => string.Equals(entry.Name, name.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

            return named.Count switch
            {
                1 => named[0],
                0 => throw new ArgumentException("The file has no animation named \"" + name + "\". " + List(animations)),
                _ => throw new ArgumentException("The file has " + named.Count + " animations named \"" + name + "\"; choose one by its index. " + List(animations))
            };
        }

        if (animations.Count == 1)
            return animations[0];

        throw new ArgumentException("The file has " + animations.Count + " animations; choose one by its index or its name. " + List(animations));
    }

    /// <summary>Describes the animations of a file in words, for a message that asks to choose one.</summary>
    /// <param name="animations">The animations.</param>
    /// <returns>The description.</returns>
    public static string List(IReadOnlyList<AnimationFileEntry> animations)
    {
        if (animations.Count == 0)
            return "The file has no animations.";

        var described = animations.Select(static entry => entry.Index + ": \"" + entry.Name + "\" (" + entry.Animation.KeyFrames.Count + " key frames, " + entry.BoneCount + " bones)");

        return "Its animations are " + string.Join(", ", described) + ".";
    }

    private static List<AnimationFileEntry> ReadModel(string path, IOGeometrySettings settings)
    {
        var importer = BaseGeometryImporter.CreateForFile(path, settings with { ProcessAnimations = true, ProcessGeometry = false }, null);
        var model = importer.ImportFromFile(path);

        if (model.Animations.Count == 0)
        {
            throw new InvalidDataException(
                "The file has no animation that can be imported. An animation needs node animations over time, with one channel for each mesh of the model, as many meshes as the moveable "
                + "has bones, and no key outside the length of the animation.");
        }

        return [.. ModelAxes.CorrectIfAsked(model.Animations, settings).Select(static (animation, number) => new AnimationFileEntry(number, animation.Name, FromModel(animation), false))];
    }
}
