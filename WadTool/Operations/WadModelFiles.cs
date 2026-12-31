#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.GeometryIO;
using TombLib.Wad;
using TombLib.Wad.ModelFiles;

namespace WadTool.Operations;

/// <summary>What an export of a whole model wrote, and what it could not write.</summary>
/// <param name="Path">The full path of the file.</param>
/// <param name="AnimationCount">The number of animations in the file.</param>
/// <param name="SkippedNote">The animations that could not be written, in words, or <see langword="null"/> when all are in the file.</param>
internal sealed record ModelExportOutcome(string Path, int AnimationCount, string? SkippedNote)
{
    /// <summary>Gets the full paths of all files that were written, the one with the model first.</summary>
    public IReadOnlyList<string> Files { get; init; } = [];
}

/// <summary>Writes whole moveables to 3D files, without the export window and the file dialog.</summary>
internal static class WadModelFiles
{
    /// <summary>Tells what an export will not write, before it runs.</summary>
    /// <param name="wad">The wad of the moveable, which may hold its skin.</param>
    /// <param name="moveable">The moveable.</param>
    /// <param name="path">The file, or its extension with the dot.</param>
    /// <param name="hasAnimations">Whether animations are chosen.</param>
    /// <returns>Sentences for the user.</returns>
    public static IReadOnlyList<string> Describe(Wad2 wad, WadMoveable moveable, string path, bool hasAnimations)
    {
        List<string> notes = [];

        if (!MoveableFile.HasAnimations(path))
            notes.Add("This format holds no animations and no skeleton: the file gets the model in the pose of its first key frame.");
        else if (hasAnimations)
            notes.Add("A 3D file has no place for state changes, commands, speeds and the links between animations. They stay in the wad.");

        if (moveable.Skin is not null)
            notes.Add("The skin of the model, with its bone weights, is not written yet. The file has the meshes of the bones.");

        if (GetMeshSource(wad, moveable) is var skin && skin != moveable)
            notes.Add("The meshes are those of " + skin.Id.ToString(wad.GameVersion) + ", which the game shows on this model.");

        return notes;
    }

    /// <summary>Prepares the export of a moveable: it takes copies of everything that it writes, so the wad may change while the export runs on another thread.</summary>
    /// <param name="wad">The wad of the moveable, which may hold its skin.</param>
    /// <param name="moveable">The moveable.</param>
    /// <param name="animations">The animations to write.</param>
    /// <param name="fullPath">The file, whose extension chooses the format; an existing one is replaced.</param>
    /// <param name="settings">The export settings.</param>
    /// <returns>Writes the file and tells what was written, or throws <see cref="InvalidOperationException"/> when it could not.</returns>
    public static Func<ModelExportOutcome> Prepare(Wad2 wad, WadMoveable moveable, IReadOnlyList<WadAnimation> animations, string fullPath, IOGeometrySettings settings)
    {
        var skin = GetMeshSource(wad, moveable);
        var copy = new WadMoveable(moveable.Id);
        string name = moveable.Id.ShortName(wad.GameVersion);
        bool hasAnimations = MoveableFile.HasAnimations(fullPath);

        copy.Bones.AddRange(moveable.Bones.Select((bone, index) => new WadBone { Name = bone.Name, OpCode = bone.OpCode, Translation = bone.Translation, Mesh = skin.Bones[index].Mesh?.Clone() }));

        // The first key frame of the moveable is the pose of the model in the file, whatever animations are chosen.
        copy.Animations.AddRange(moveable.Animations.Take(GetPosedCount(moveable)).Select(static animation => animation.Clone()));

        List<WadAnimation> written = hasAnimations ? [.. animations.Select(static animation => animation.Clone())] : [];

        return () =>
        {
            try
            {
                var result = MoveableFile.Write(fullPath, name, copy, written, settings);

                string? skipped = result.SkippedAnimations.Count > 0
                    ? "Without key frames for the bones of this model, so not in the file: " + string.Join(", ", result.SkippedAnimations) + "."
                    : null;

                return new(fullPath, result.AnimationCount, skipped) { Files = ExportedFiles.List(fullPath, result.Textures) };
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                throw new InvalidOperationException("The model could not be exported: " + exception.Message, exception);
            }
        };
    }

    // The number of animations up to the first one with key frames.
    private static int GetPosedCount(WadMoveable moveable)
        => moveable.Animations.FindIndex(animation => animation.KeyFrames.Exists(keyFrame => keyFrame.Angles.Count == moveable.Bones.Count)) + 1;

    // A skin of another skeleton has no mesh for some of the bones, so the meshes of the moveable are taken then.
    private static WadMoveable GetMeshSource(Wad2 wad, WadMoveable moveable)
        => WadAnimationPoses.GetSkin(wad, moveable) is var skin && skin.Bones.Count == moveable.Bones.Count ? skin : moveable;
}
