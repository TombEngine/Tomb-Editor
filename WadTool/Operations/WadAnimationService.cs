#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData.Analysis.WadValidation;
using TombLib.Wad;
using TombLib.Wad.AnimationEditing;
using TombLib.Wad.AnimationFiles;
using TombLib.Workbench.AgentBridge;
using WadTool.Sessions;

namespace WadTool.Operations;

/// <summary>The key frames that an insertion copies.</summary>
/// <param name="Area">The wad of the moveable.</param>
/// <param name="Id">The moveable.</param>
/// <param name="Index">The index of the animation.</param>
/// <param name="First">The first key frame, or <see langword="null"/> for the first one of the animation.</param>
/// <param name="Last">The last key frame, or <see langword="null"/> for the last one of the animation.</param>
internal sealed record KeyFrameSource(WadArea Area, IWadObjectId Id, int Index, int? First, int? Last);

/// <summary>What an edit of an animation did.</summary>
/// <param name="Changed">Whether something changed, so the history has a step.</param>
/// <param name="Warnings">What may need a fix, in words.</param>
internal sealed record AnimationEditOutcome(bool Changed, IReadOnlyList<string> Warnings);

/// <summary>What a batch import did.</summary>
/// <param name="Imported">The files that were imported, with the index of their animation.</param>
/// <param name="Skipped">The files that were not, with the reason.</param>
/// <param name="Filled">The number of animations that were added for the indices without a file.</param>
/// <param name="Warnings">What may need a fix, in words.</param>
internal sealed record AnimationBatchOutcome(
    IReadOnlyList<(int Index, string File)> Imported,
    IReadOnlyList<(string File, string Reason)> Skipped,
    int Filled,
    IReadOnlyList<string> Warnings);

/// <summary>
/// Changes the key frames of the animations of the destination wad without the animation editor, repairs the animations, and writes and reads them as files: the operations of the commands that
/// do what the Frames and Animations menus of the editor do.
/// </summary>
/// <remarks>
/// Every change is one step of the history (<see cref="WadContentService.Commit"/>), with the same rules as the changes of <see cref="WadContentService"/>: a bad argument throws
/// <see cref="ArgumentException"/>, a state that does not allow the change throws <see cref="InvalidOperationException"/>, both before anything changed, and a change that would change nothing
/// records no step.
/// </remarks>
/// <param name="content">Finds the objects of the open wads and puts the changed ones into the destination.</param>
/// <param name="configuration">The configuration, which gives the preset of the 3D importer that was used last.</param>
public sealed class WadAnimationService(WadContentService content, Configuration configuration)
{
    /// <summary>The most animations that a batch import adds for the indices without a file: a larger gap is most likely a number in the file name that is no index.</summary>
    public const int MaxFilledAnimations = 1000;

    /// <summary>Changes values of key frames.</summary>
    /// <param name="target">The animation.</param>
    /// <param name="changes">The changes, each with the index of its key frame.</param>
    /// <returns>What the edit did.</returns>
    internal AnimationEditOutcome SetKeyFrames(AnimationTarget target, IReadOnlyList<(int KeyFrame, KeyFrameChange Change)> changes)
    {
        if (changes.Count == 0)
            throw new ArgumentException("Name at least one key frame to change.");

        if (changes.GroupBy(static change => change.KeyFrame).FirstOrDefault(static same => same.Skip(1).Any()) is { } twice)
            throw new ArgumentException("Key frame " + twice.Key + " is named twice.");

        return Edit("StepSetKeyFrames", target, animation =>
        {
            foreach (var (keyFrame, change) in changes)
            {
                _ = WadKeyFrameEdits.RequireRange(animation, keyFrame, keyFrame);
                animation.KeyFrames[keyFrame] = WadKeyFrameEdits.Apply(animation.KeyFrames[keyFrame], change);
            }

            return null;
        });
    }

    /// <summary>Inserts key frames with given values. What is not given is copied from the key frame before the place, or from the one after it at the start of the animation.</summary>
    /// <param name="target">The animation.</param>
    /// <param name="at">The index that the first new key frame gets, or <see langword="null"/> for the end.</param>
    /// <param name="values">The values, one per new key frame.</param>
    /// <returns>What the edit did.</returns>
    internal AnimationEditOutcome InsertKeyFrames(AnimationTarget target, int? at, IReadOnlyList<KeyFrameChange> values)
    {
        if (values.Count == 0)
            throw new ArgumentException("Insert at least one key frame.");

        return Insert(target, at, values.Count, (moveable, animation, index) =>
        {
            var model = animation.KeyFrames.Count == 0 ? KeyFrameEdits.CreateRestPose(moveable.Bones.Count) : animation.KeyFrames[Math.Max(index - 1, 0)];

            return [.. values.Select(change => WadKeyFrameEdits.Apply(model, change).Clone())];
        });
    }

    /// <summary>Inserts copies of the key frame before the place, or of the one after it at the start of the animation.</summary>
    /// <param name="target">The animation.</param>
    /// <param name="at">The index that the first new key frame gets, or <see langword="null"/> for the end.</param>
    /// <param name="count">The number of copies.</param>
    /// <returns>What the edit did.</returns>
    internal AnimationEditOutcome InsertKeyFrames(AnimationTarget target, int? at, int count)
    {
        // The length is checked before the list of the copies is made.
        WadKeyFrameEdits.RequireLength(count, 1);

        return InsertKeyFrames(target, at, [.. Enumerable.Repeat(new KeyFrameChange(null, null, []), Math.Max(count, 0))]);
    }

    /// <summary>Inserts copies of the key frames of an animation of either wad.</summary>
    /// <param name="target">The animation.</param>
    /// <param name="at">The index that the first new key frame gets, or <see langword="null"/> for the end.</param>
    /// <param name="source">The key frames to copy.</param>
    /// <returns>What the edit did.</returns>
    internal AnimationEditOutcome InsertKeyFrames(AnimationTarget target, int? at, KeyFrameSource source)
    {
        var copied = WadKeyFrameEdits.Require(content.RequireMoveable(source.Area, source.Id), source.Index, null);
        var (first, last) = WadKeyFrameEdits.RequireRange(copied, source.First, source.Last);
        List<WadKeyFrame> keyFrames = copied.KeyFrames.GetRange(first, last - first + 1);

        int bones = content.RequireMoveable(WadArea.Destination, target.Id).Bones.Count;

        if (keyFrames.Find(keyFrame => keyFrame.Angles.Count != bones) is { } mismatch)
            throw new ArgumentException("The key frames to copy rotate " + mismatch.Angles.Count + " bones, and the moveable has " + bones + ": copy from an animation with the same skeleton.");

        return Insert(target, at, keyFrames.Count, (_, _, _) => keyFrames.ConvertAll(static keyFrame => keyFrame.Clone()));
    }

    /// <summary>Deletes a range of key frames.</summary>
    /// <param name="target">The animation.</param>
    /// <param name="first">The first key frame.</param>
    /// <param name="last">The last key frame, or <see langword="null"/> for <paramref name="first"/> alone.</param>
    /// <returns>What the edit did.</returns>
    internal AnimationEditOutcome DeleteKeyFrames(AnimationTarget target, int first, int? last)
        => Edit("StepDeleteKeyFrames", target, animation =>
        {
            var range = WadKeyFrameEdits.RequireRange(animation, first, last ?? first);

            if (range.Last - range.First + 1 == animation.KeyFrames.Count)
                throw new ArgumentException("An animation needs at least one key frame; delete the animation with animation.delete.");

            return KeyFrameEdits.Delete(animation, range.First, range.Last);
        }, requireSkeleton: false);

    /// <summary>Deletes the last key frame and every nth key frame before it, so the animation plays faster.</summary>
    /// <param name="target">The animation.</param>
    /// <param name="step">The distance between two deleted key frames.</param>
    /// <returns>What the edit did.</returns>
    internal AnimationEditOutcome DeleteEveryNthKeyFrame(AnimationTarget target, int step)
    {
        if (step < 2)
            throw new ArgumentException("Every second key frame or fewer can be deleted: everyNth is at least 2, not " + step + ".");

        return Edit("StepDeleteKeyFrames", target, animation =>
        {
            if (animation.KeyFrames.Count < 2)
                throw new ArgumentException("An animation needs at least one key frame, and this one has " + animation.KeyFrames.Count + ".");

            return KeyFrameEdits.DeleteEveryNth(animation, step);
        }, requireSkeleton: false);
    }

    /// <summary>Replaces the key frames between two key frames with blended ones.</summary>
    /// <param name="target">The animation.</param>
    /// <param name="first">The key frame that the blend starts from.</param>
    /// <param name="last">The key frame that it ends at; the first one of the animation when <paramref name="first"/> is the last one, to close a loop.</param>
    /// <param name="count">The number of blended key frames.</param>
    /// <returns>What the edit did.</returns>
    internal AnimationEditOutcome InterpolateKeyFrames(AnimationTarget target, int first, int last, int count)
    {
        if (count < 0)
            throw new ArgumentException("The number of key frames to insert must not be negative.");

        var outcome = Edit("StepInterpolateKeyFrames", target, animation =>
        {
            _ = WadKeyFrameEdits.RequireRange(animation, first, first);
            _ = WadKeyFrameEdits.RequireRange(animation, last, last);

            int keyFrames = animation.KeyFrames.Count;

            if (first == last || (first > last && (first != keyFrames - 1 || last != 0)))
                throw new ArgumentException("The blend goes from an earlier key frame to a later one, or from the last one (" + (keyFrames - 1) + ") to 0 to close a loop, not from " + first + " to " + last + ".");

            WadKeyFrameEdits.RequireLength(keyFrames - Math.Max(last - first - 1, 0) + (long)count, animation.FrameRate);

            return KeyFrameEdits.Interpolate(animation, first, last, count);
        });

        return count == 0 ? outcome : WithEndCheck(target, outcome, first + count);
    }

    /// <summary>Slows an animation down with blended key frames.</summary>
    /// <param name="target">The animation.</param>
    /// <param name="multiplier">The factor of the length.</param>
    /// <returns>What the edit did.</returns>
    internal AnimationEditOutcome Stretch(AnimationTarget target, int multiplier)
    {
        if (multiplier < 2)
            throw new ArgumentException("The multiplier is at least 2, not " + multiplier + ".");

        return Edit("StepResampleAnimation", target, animation =>
        {
            RequireTwoKeyFrames(animation);
            WadKeyFrameEdits.RequireLength(((animation.KeyFrames.Count - 1L) * multiplier) + 1, animation.FrameRate);

            return KeyFrameEdits.Resample(animation, multiplier);
        });
    }

    /// <summary>Gives an animation a key frame for every game frame, with the same movement.</summary>
    /// <param name="target">The animation.</param>
    /// <returns>What the edit did.</returns>
    internal AnimationEditOutcome ResampleToGameFrames(AnimationTarget target)
        => Edit("StepResampleAnimation", target, static animation =>
        {
            WadKeyFrameEdits.RequireLength(animation.KeyFrames.Count, animation.FrameRate);

            return KeyFrameEdits.ResampleToGameFrames(animation);
        });

    /// <summary>Turns a range of key frames around.</summary>
    /// <param name="target">The animation.</param>
    /// <param name="first">The first key frame, or <see langword="null"/> for the first one of the animation.</param>
    /// <param name="last">The last key frame, or <see langword="null"/> for the last one of the animation.</param>
    /// <returns>What the edit did.</returns>
    internal AnimationEditOutcome Reverse(AnimationTarget target, int? first, int? last)
        => Edit("StepReverseAnimation", target, animation =>
        {
            var range = WadKeyFrameEdits.RequireRange(animation, first, last);

            return KeyFrameEdits.Reverse(animation, range.First, range.Last);
        }, requireSkeleton: false);

    /// <summary>Mirrors a range of key frames from left to right.</summary>
    /// <param name="target">The animation.</param>
    /// <param name="first">The first key frame, or <see langword="null"/> for the first one of the animation.</param>
    /// <param name="last">The last key frame, or <see langword="null"/> for the last one of the animation.</param>
    /// <returns>What the edit did.</returns>
    internal AnimationEditOutcome Mirror(AnimationTarget target, int? first, int? last)
    {
        var moveable = content.RequireMoveable(WadArea.Destination, target.Id);
        List<string> warnings = [];

        var outcome = Edit("StepMirrorAnimation", target, animation =>
        {
            var range = WadKeyFrameEdits.RequireRange(animation, first, last);

            if (moveable.Bones.Count == 0)
                throw new ArgumentException("The moveable has no bones.");

            bool flipDepth = KeyFrameEdits.MirrorFlipsDepth(animation.KeyFrames);

            // The editor warns about the same cases: the pairs are found by the shape of the skeleton.
            if (flipDepth)
                warnings.Add("Most key frames turn the root by a quarter turn, so the left and right bones were paired along the depth axis: check the result.");
            else if (!moveable.Id.Equals(WadMoveableId.Lara) && moveable.Bones.Count > 3)
                warnings.Add("The left and right bones were found by the shape of the skeleton, which can fail for other objects than Lara: check the result.");

            KeyFrameEdits.Mirror(animation, WadAnimationPoses.GetBonePairs(moveable, flipDepth), range.First, range.Last);

            return null;
        });

        return outcome with { Warnings = [.. warnings, .. outcome.Warnings] };
    }

    /// <summary>Splits an animation in two at a key frame, which both parts have; the second part goes to the end of the list.</summary>
    /// <param name="target">The animation.</param>
    /// <param name="keyFrame">The key frame.</param>
    /// <param name="name">The name of the second part, or <see langword="null"/> for the one that the editor gives.</param>
    /// <param name="link">Whether the first part leads to the second one.</param>
    /// <returns>The index of the second part.</returns>
    internal int Split(AnimationTarget target, int keyFrame, string? name, bool link)
    {
        var (wad, moveable) = Require(target);
        int secondIndex = moveable.Animations.Count;

        _ = content.Commit("StepSplitAnimation", wad, WadKeyFrameEdits.WithSplit(moveable, target.Index, keyFrame, name, link));

        return secondIndex;
    }

    /// <summary>Repairs broken links and frame ranges of animations, as the Animation Fixer does.</summary>
    /// <param name="id">The moveable.</param>
    /// <param name="fingerprint">The fingerprint of the animation list, or <see langword="null"/> to skip the check.</param>
    /// <param name="indices">The indices of the animations, or <see langword="null"/> for all.</param>
    /// <param name="fixes">What to repair.</param>
    /// <returns>The indices of the animations that changed.</returns>
    internal IReadOnlyList<int> Fix(IWadObjectId id, string? fingerprint, IReadOnlyList<int>? indices, IReadOnlyCollection<WadAnimationFix> fixes)
    {
        var wad = content.RequireWad(WadArea.Destination);
        var moveable = content.RequireMoveable(WadArea.Destination, id);

        WadAnimationEdits.RequireFingerprint(moveable, fingerprint);

        if (fixes.Count == 0)
            throw new ArgumentException("Name at least one repair, or leave fixes out for all but the names.");

        if (WadKeyFrameEdits.WithFixes(moveable, RequireIndices(moveable, indices), fixes, wad.GameVersion, out var changed) is { } replacement)
            _ = content.Commit("StepFixAnimations", wad, replacement);

        return changed;
    }

    /// <summary>Changes the bounding boxes of key frames.</summary>
    /// <param name="target">The animation; an index of <see langword="null"/> stands for every animation of the moveable.</param>
    /// <param name="first">The first key frame, or <see langword="null"/> for the first one of the animation.</param>
    /// <param name="last">The last key frame, or <see langword="null"/> for the last one of the animation.</param>
    /// <param name="change">Makes the new boxes of key frames from the wad and the moveable.</param>
    /// <returns>What the edit did.</returns>
    internal AnimationEditOutcome SetBoxes(
        (IWadObjectId Id, int? Index, string? Fingerprint, string? KeyFramesFingerprint) target,
        int? first,
        int? last,
        Func<Wad2, WadMoveable, IReadOnlyList<WadKeyFrame>, IReadOnlyList<BoundingBox>> change)
    {
        if (target.Index is { } index)
            return Edit("StepSetBoundingBoxes", new AnimationTarget(target.Id, index, target.Fingerprint, target.KeyFramesFingerprint), animation => SetBoxes(animation, first, last));

        if (first is not null || last is not null || target.KeyFramesFingerprint is not null)
            throw new ArgumentException("A range of key frames and their fingerprint belong to one animation: name it with index.");

        var wad = content.RequireWad(WadArea.Destination);
        var moveable = content.RequireMoveable(WadArea.Destination, target.Id);

        WadAnimationEdits.RequireFingerprint(moveable, target.Fingerprint);

        var replacement = moveable;

        for (int i = 0; i < moveable.Animations.Count; i++)
        {
            if (moveable.Animations[i].KeyFrames.Count == 0)
                continue;

            WadKeyFrameEdits.RequireSkeleton(moveable, moveable.Animations[i]);
            replacement = WadKeyFrameEdits.With(replacement, i, animation => SetBoxes(animation, null, null), []) ?? replacement;
        }

        return new AnimationEditOutcome(replacement != moveable && content.Commit("StepSetBoundingBoxes", wad, replacement), []);

        GameFrameMap? SetBoxes(WadAnimation animation, int? from, int? to)
        {
            var range = WadKeyFrameEdits.RequireRange(animation, from, to);
            var keyFrames = animation.KeyFrames.GetRange(range.First, range.Last - range.First + 1);
            var boxes = change(content.RequireWad(WadArea.Destination), content.RequireMoveable(WadArea.Destination, target.Id), keyFrames);

            for (int i = 0; i < keyFrames.Count; i++)
                animation.KeyFrames[range.First + i] = WadKeyFrameEdits.Apply(keyFrames[i], new KeyFrameChange(null, boxes[i], []));

            return null;
        }
    }

    /// <summary>Writes an animation to an XML file of the animation editor.</summary>
    /// <param name="area">The wad of the moveable.</param>
    /// <param name="id">The moveable.</param>
    /// <param name="index">The index of the animation.</param>
    /// <param name="fingerprint">The fingerprint of the animation list, or <see langword="null"/> to skip the check.</param>
    /// <param name="path">The file.</param>
    /// <param name="overwrite">Whether a file that exists may be replaced.</param>
    /// <returns>The file that was written.</returns>
    /// <exception cref="InvalidOperationException">The wad is not open, the list changed, or the file could not be written.</exception>
    /// <exception cref="ArgumentException">The moveable, the index or the path is not valid.</exception>
    public string Export(WadArea area, IWadObjectId id, int index, string? fingerprint, string? path, bool overwrite)
    {
        var moveable = content.RequireMoveable(area, id);

        WadAnimationEdits.RequireFingerprint(moveable, fingerprint);
        WadAnimationEdits.RequireIndex(moveable, index);

        string fullPath = AgentFilePaths.RequireWritablePath(path, "animation file", ".anim");

        AgentFilePaths.RequireFreeOrOverwrite(fullPath, overwrite);
        Write(moveable.Animations[index], fullPath, 0);

        return fullPath;
    }

    /// <summary>Writes animations to numbered XML files of a folder, as the batch export of the animation editor does.</summary>
    /// <param name="area">The wad of the moveable.</param>
    /// <param name="id">The moveable.</param>
    /// <param name="indices">The indices of the animations, or <see langword="null"/> for all.</param>
    /// <param name="fingerprint">The fingerprint of the animation list, or <see langword="null"/> to skip the check.</param>
    /// <param name="folder">The folder, which exists.</param>
    /// <param name="overwrite">Whether files that exist may be replaced.</param>
    /// <returns>The files that were written, by the index of their animation.</returns>
    /// <exception cref="InvalidOperationException">The wad is not open, the list changed, or a file could not be written; the files before it are written then.</exception>
    /// <exception cref="ArgumentException">The moveable, an index or the folder is not valid, or a file exists already; no file is written then.</exception>
    public IReadOnlyList<(int Index, string File)> ExportBatch(WadArea area, IWadObjectId id, IReadOnlyList<int>? indices, string? fingerprint, string? folder, bool overwrite)
    {
        var moveable = content.RequireMoveable(area, id);

        WadAnimationEdits.RequireFingerprint(moveable, fingerprint);

        string fullPath = AgentFilePaths.RequireExistingFolder(folder, "folder");
        List<(int Index, string File)> files = [.. RequireIndices(moveable, indices)
            .Select(index => (index, Path.Combine(fullPath, WadAnimationFiles.GetExportName(index, moveable.Animations[index].Name))))];

        // A file in the way stops the export before the first file is written.
        foreach (var (_, file) in files)
            AgentFilePaths.RequireFreeOrOverwrite(file, overwrite);

        for (int i = 0; i < files.Count; i++)
            Write(moveable.Animations[files[i].Index], files[i].File, i);

        return files;
    }

    /// <summary>Imports the numbered XML files of a folder in place of the animations with their numbers, as the batch import of the animation editor does, as one step.</summary>
    /// <param name="id">The moveable.</param>
    /// <param name="folder">The folder.</param>
    /// <param name="fillMissing">Whether a number past the animations adds animations up to it; without it the file is skipped.</param>
    /// <param name="fingerprint">The fingerprint of the animation list, or <see langword="null"/> to skip the check.</param>
    /// <returns>What was imported and what was not.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open, or the list changed.</exception>
    /// <exception cref="ArgumentException">The moveable or the folder is not valid, or the folder has no numbered file.</exception>
    internal AnimationBatchOutcome ImportBatch(IWadObjectId id, string? folder, bool fillMissing, string? fingerprint)
    {
        var wad = content.RequireWad(WadArea.Destination);
        var moveable = content.RequireMoveable(WadArea.Destination, id);

        WadAnimationEdits.RequireFingerprint(moveable, fingerprint);

        string fullPath = AgentFilePaths.RequireExistingFolder(folder, "folder");
        var files = WadAnimationFiles.FindNumbered(fullPath);

        if (files.Count == 0)
            throw new ArgumentException("The folder \"" + fullPath + "\" has no .anim file with a number in its name; animation.import reads a single file.");

        List<(int Index, string File)> imported = [];
        List<(string File, string Reason)> skipped = [];
        var replacement = moveable;

        foreach (var (index, file) in files)
        {
            try
            {
                replacement = WithFile(replacement, index, file);
                imported.Add((index, file));
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or CommandInvalidArgumentsException)
            {
                skipped.Add((file, exception.Message));
            }
        }

        if (imported.Count > 0)
            _ = content.Commit("StepImportAnimations", wad, replacement);

        var warnings = imported.SelectMany(entry => WadAnimationImport.CheckReferences(replacement, entry.Index).Select(problem => "Animation " + entry.Index + ": " + problem));

        return new AnimationBatchOutcome(imported, skipped, replacement.Animations.Count - moveable.Animations.Count - imported.Count(entry => entry.Index >= moveable.Animations.Count), [.. warnings]);

        WadMoveable WithFile(WadMoveable current, int index, string file)
        {
            if (imported.Exists(entry => entry.Index == index))
                throw new ArgumentException("Another file has the number " + index + ".");

            int missing = index - current.Animations.Count + 1;

            if (missing > 0 && !fillMissing)
                throw new ArgumentException("The moveable has no animation " + index + "; it has " + current.Animations.Count + ". Give fillMissing to add animations up to it.");

            if (missing > MaxFilledAnimations)
                throw new ArgumentException("The number " + index + " is too far past the " + current.Animations.Count + " animations of the moveable to be an index.");

            var entry = WadAnimationFiles.Read(file, null, configuration.GeometryIO_LastUsedAnimationPresetName, index).Animations[0];
            var filled = current;

            for (int i = 0; i < missing; i++)
                filled = WadAnimationEdits.WithAdded(filled, WadAnimationEdits.CreateRestPose(filled, "Empty animation " + filled.Animations.Count));

            return WadAnimationImport.With(filled, entry, index, null, Path.GetFileNameWithoutExtension(file), false, []);
        }
    }

    private static void Write(WadAnimation animation, string file, int written)
    {
        if (!WadAnimationFiles.WriteXml(animation, file))
            throw new InvalidOperationException("The file \"" + file + "\" could not be written" + (written == 0 ? "." : "; the " + written + " files before it were."));
    }

    private AnimationEditOutcome Insert(AnimationTarget target, int? at, int count, Func<WadMoveable, WadAnimation, int, IReadOnlyCollection<WadKeyFrame>> create)
    {
        var moveable = content.RequireMoveable(WadArea.Destination, target.Id);

        int lastInserted = 0;

        var outcome = Edit("StepInsertKeyFrames", target, animation =>
        {
            int index = at ?? animation.KeyFrames.Count;

            if (index < 0 || index > animation.KeyFrames.Count)
                throw new ArgumentException("New key frames go to an index from 0 to " + animation.KeyFrames.Count + ", not " + index + ".");

            WadKeyFrameEdits.RequireLength((long)animation.KeyFrames.Count + count, animation.FrameRate);

            lastInserted = index + count - 1;

            return KeyFrameEdits.Insert(animation, index, create(moveable, animation, index));
        });

        return WithEndCheck(target, outcome, lastInserted);
    }

    // Warns when an animation that ends early does not play all of the key frames that an edit added.
    private AnimationEditOutcome WithEndCheck(AnimationTarget target, AnimationEditOutcome outcome, int lastAdded)
    {
        var animation = content.RequireMoveable(WadArea.Destination, target.Id).Animations[target.Index];
        int frameRate = Math.Max((int)animation.FrameRate, 1);

        // An end between the last added key frame and the one before it still plays the blend to the last one.
        if (!outcome.Changed || KeyFrameEdits.PlaysToEnd(animation) || animation.EndFrame > (lastAdded - 1) * frameRate)
            return outcome;

        string warning = "The animation ends at game frame " + animation.EndFrame + ", as it did before its last key frame, and the last new key frame is at game frame " + (lastAdded * frameRate)
            + ", so the game does not play all of the new key frames: raise endFrame with animation.setProperties when it should.";

        return outcome with { Warnings = [.. outcome.Warnings, warning] };
    }

    // Runs an edit of the key frames of one animation as one step.
    private AnimationEditOutcome Edit(string step, AnimationTarget target, Func<WadAnimation, GameFrameMap?> edit, bool requireSkeleton = true)
    {
        var (wad, moveable) = Require(target);

        if (requireSkeleton)
            WadKeyFrameEdits.RequireSkeleton(moveable, moveable.Animations[target.Index]);

        List<string> warnings = [];
        bool changed = WadKeyFrameEdits.With(moveable, target.Index, edit, warnings) is { } replacement && content.Commit(step, wad, replacement);

        return new AnimationEditOutcome(changed, warnings);
    }

    private (Wad2 Wad, WadMoveable Moveable) Require(AnimationTarget target)
    {
        var wad = content.RequireWad(WadArea.Destination);
        var moveable = content.RequireMoveable(WadArea.Destination, target.Id);

        WadAnimationEdits.RequireFingerprint(moveable, target.Fingerprint);
        _ = WadKeyFrameEdits.Require(moveable, target.Index, target.KeyFramesFingerprint);

        return (wad, moveable);
    }

    private static IReadOnlyList<int> RequireIndices(WadMoveable moveable, IReadOnlyList<int>? indices)
    {
        if (indices is null)
            return [.. Enumerable.Range(0, moveable.Animations.Count)];

        if (indices.Count == 0)
            throw new ArgumentException("Name at least one animation, or leave the indices out for all.");

        foreach (int index in indices)
            WadAnimationEdits.RequireIndex(moveable, index);

        return [.. indices.Distinct()];
    }

    private static void RequireTwoKeyFrames(WadAnimation animation)
    {
        if (animation.KeyFrames.Count < 2)
            throw new ArgumentException("The animation has " + animation.KeyFrames.Count + " key frames; there is nothing to blend between.");
    }
}

/// <summary>An animation of the destination wad that an edit of its key frames names.</summary>
/// <param name="Id">The moveable.</param>
/// <param name="Index">The index of the animation.</param>
/// <param name="Fingerprint">The fingerprint of the animation list, or <see langword="null"/> to skip the check.</param>
/// <param name="KeyFramesFingerprint">The fingerprint of the key frames of the animation, or <see langword="null"/> to skip the check.</param>
internal sealed record AnimationTarget(IWadObjectId Id, int Index, string? Fingerprint, string? KeyFramesFingerprint);
