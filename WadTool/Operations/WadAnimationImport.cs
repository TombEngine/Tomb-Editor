#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.Wad;
using TombLib.Wad.AnimationEditing;
using TombLib.Wad.AnimationFiles;

namespace WadTool.Operations;

/// <summary>What an animation import asks for, apart from the moveable.</summary>
/// <param name="Path">The animation file.</param>
/// <param name="FileAnimationIndex">The index of the animation in the file, or <see langword="null"/>.</param>
/// <param name="FileAnimationName">The name of the animation in the file, or <see langword="null"/>.</param>
/// <param name="Replace">The index of the animation of the moveable to replace, or <see langword="null"/> to add one at the end.</param>
/// <param name="Name">The name of the animation in the moveable, or <see langword="null"/> for the default.</param>
/// <param name="Preset">The animation preset of the 3D importer, or <see langword="null"/> for the default.</param>
/// <param name="FramesOnly">Whether only the key frames of the file are taken, so that the replaced animation keeps everything else.</param>
public sealed record AnimationImportRequest(string? Path, int? FileAnimationIndex, string? FileAnimationName, int? Replace, string? Name, string? Preset, bool FramesOnly = false);

/// <summary>What an animation import did.</summary>
/// <param name="Index">The index of the imported animation in the moveable.</param>
/// <param name="Format">The kind of the file.</param>
/// <param name="Source">The animation of the file that was imported.</param>
/// <param name="Warnings">What may need a fix, in words.</param>
public sealed record AnimationImportOutcome(int Index, AnimationFileFormat Format, AnimationFileEntry Source, IReadOnlyList<string> Warnings);

/// <summary>
/// Puts an animation of a file into a moveable as the Import button of the animation editor does, without the editor: as a new animation at the end of the list or in place of one, after
/// checking that the animation rotates as many bones as the moveable has. Every import makes a new instance of the moveable (<see cref="WadObjectEdits.CopyMoveable"/>).
/// </summary>
internal static class WadAnimationImport
{
    // The name that a wad animation has when nothing named it.
    private static readonly string s_defaultName = new WadAnimation().Name;

    /// <summary>Makes a copy of a moveable with an animation of a file added or in place of one of its animations.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="source">The animation of the file, which the copy may own.</param>
    /// <param name="replace">The index of the animation to replace, or <see langword="null"/> to add the animation at the end.</param>
    /// <param name="name">The name of the animation in the moveable, or <see langword="null"/> for the name of the file or of the replaced animation.</param>
    /// <param name="fileName">The name of the file without its extension, which names a new animation that the file does not name.</param>
    /// <param name="framesOnly">Whether only the key frames of the file are taken, so that the replaced animation keeps everything else.</param>
    /// <param name="warnings">Gets what an import of key frames changed besides them, in words.</param>
    /// <returns>The copy.</returns>
    /// <exception cref="ArgumentException">The index or the name is not valid, or the animation has no key frames or another number of bones than the moveable.</exception>
    /// <remarks>
    /// An animation with parameters (XML and TRW) is taken whole, unless <paramref name="framesOnly"/> is set. An animation of a model file has only key frames, so in place of an animation it
    /// always keeps the parameters of the replaced one (<see cref="KeyFrameImport"/>).
    /// </remarks>
    public static WadMoveable With(WadMoveable moveable, AnimationFileEntry source, int? replace, string? name, string fileName, bool framesOnly, ICollection<string> warnings)
    {
        if (replace is { } index)
            WadAnimationEdits.RequireIndex(moveable, index);
        else if (framesOnly)
            throw new ArgumentException("Only the frames of an animation can be imported in place of an animation: name it with replace.");

        if (name is not null && string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("The name of an animation must not be empty.");

        RequireSkeleton(moveable, source);

        if (replace is { } target && (framesOnly || !source.HasProperties))
            return WithKeyFrames(moveable, target, source, name, warnings);

        var animation = source.Animation;

        if (name is not null)
            animation.Name = name.Trim();
        else if (string.IsNullOrWhiteSpace(animation.Name) || animation.Name == s_defaultName)
            animation.Name = replace is { } replaced ? moveable.Animations[replaced].Name : fileName;

        var copy = WadObjectEdits.CopyMoveable(moveable);

        if (replace is { } place)
            copy.Animations[place] = animation;
        else
            copy.Animations.Add(animation);

        return copy;
    }

    /// <summary>Checks that an animation is not too long with the key frames of another one.</summary>
    /// <param name="animation">The animation that gets the key frames.</param>
    /// <param name="source">The animation with the key frames.</param>
    /// <param name="hasTiming">Whether the frame rate of <paramref name="source"/> is real.</param>
    /// <exception cref="ArgumentException">The animation would be too long.</exception>
    public static void RequireLength(WadAnimation animation, WadAnimation source, bool hasTiming)
        => WadKeyFrameEdits.RequireLength(source.KeyFrames.Count, KeyFrameImport.GetFrameRate(animation, source, hasTiming));

    /// <summary>Tells in words what an import of key frames changed besides the key frames.</summary>
    /// <param name="report">What the import changed.</param>
    /// <param name="linksMoved">Whether a link of an animation led to a frame past the new end.</param>
    /// <returns>The sentences; empty when the new key frames fit the old ones.</returns>
    public static IReadOnlyList<string> Describe(KeyFrameImportReport report, bool linksMoved)
    {
        List<string> notes = [];
        var map = report.Map;

        if (map.NewLast != map.OldLast)
        {
            notes.Add("The animation has " + (map.NewLast + 1) + " game frames now instead of " + (map.OldLast + 1) + ". Its commands and state changes keep their frame numbers"
                + (map.NewLast > map.OldLast ? "; a state change that covered the whole animation still does." : "."));
        }

        if (report.MovedCommands > 0)
            notes.Add("Commands past the new end, now at the last frame: " + report.MovedCommands + ".");

        if (report.ShortenedRanges > 0)
            notes.Add("State changes past the new end, now ending at the last frame: " + report.ShortenedRanges + ".");

        if (linksMoved)
            notes.Add("Animations that led to a frame past the new end lead to the last frame now.");

        if (report.FrameRate != report.OldFrameRate)
            notes.Add("The frame rate is " + report.FrameRate + " now instead of " + report.OldFrameRate + ", as in the file.");

        if (report.KeepsOldBoxes)
            notes.Add("The collision boxes are still the ones from before, because the file has none.");

        return notes;
    }

    /// <summary>Lists what refers to an animation or a frame that the moveable does not have, as the animation editor warns after an import.</summary>
    /// <param name="moveable">The moveable.</param>
    /// <param name="index">The index of the animation to check.</param>
    /// <returns>The problems, in words; empty when there is none.</returns>
    public static IReadOnlyList<string> CheckReferences(WadMoveable moveable, int index)
    {
        var animation = moveable.Animations[index];
        int count = moveable.Animations.Count;
        var problems = new List<string>();

        if (animation.NextAnimation >= count)
        {
            problems.Add("The next animation is " + animation.NextAnimation + ", which the moveable does not have (it has " + count + " animations).");
        }
        else
        {
            int frames = moveable.Animations[animation.NextAnimation].GetRealNumberOfFrames();

            if (animation.NextFrame > frames)
                problems.Add("The next frame is " + animation.NextFrame + ", past the " + frames + " frames of the next animation " + animation.NextAnimation + ".");
        }

        var missing = animation.StateChanges
            .SelectMany(static change => change.Dispatches.Select(dispatch => (change.StateId, dispatch.NextAnimation)))
            .Where(pair => pair.NextAnimation >= count)
            .ToList();

        if (missing.Count > 0)
        {
            problems.Add("State changes lead to animations that the moveable does not have (it has " + count + "): "
                + string.Join(", ", missing.Select(static pair => "state " + pair.StateId + " to animation " + pair.NextAnimation)) + ".");
        }

        return problems;
    }

    private static void RequireSkeleton(WadMoveable moveable, AnimationFileEntry source)
    {
        var keyFrames = source.Animation.KeyFrames;

        if (keyFrames.Count == 0)
            throw new ArgumentException("The animation \"" + source.Name + "\" of the file has no key frames.");

        int bones = moveable.Bones.Count;
        var mismatch = keyFrames.FirstOrDefault(frame => frame.Angles.Count != bones);

        if (mismatch is null)
            return;

        throw new ArgumentException(
            "The animation \"" + source.Name + "\" of the file rotates " + mismatch.Angles.Count + " bones, and the moveable " + moveable.Id.TypeId + " has " + bones + ": an animation fits "
            + "only a moveable with the same skeleton. Import it into a moveable with " + mismatch.Angles.Count + " bones (copy one with that skeleton with object.copy first), or export the "
            + "animation from a model with " + bones + " bones. Nothing was changed.");
    }

    private static WadMoveable WithKeyFrames(WadMoveable moveable, int index, AnimationFileEntry source, string? name, ICollection<string> warnings)
    {
        KeyFrameImportReport? report = null;

        RequireLength(moveable.Animations[index], source.Animation, source.HasProperties);

        var copy = WadKeyFrameEdits.With(moveable, index, animation =>
        {
            report = KeyFrameImport.Import(animation, source.Animation, source.HasProperties);

            if (name is not null)
                animation.Name = name.Trim();

            // The import moved the commands and the ranges of the animation itself.
            return null;
        }, warnings) ?? WadObjectEdits.CopyMoveable(moveable);

        bool linksMoved = WadKeyFrameEdits.MoveLinks(copy, index, report!.Map);

        foreach (string note in Describe(report, linksMoved))
            warnings.Add(note);

        return copy;
    }
}
