#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib;
using TombLib.LevelData.Analysis.WadValidation;
using TombLib.Wad;
using TombLib.Wad.AnimationEditing;
using WadTool.Extensions;
using WadTool.Operations;

namespace WadTool.ExtensionHosting;

// The tools of the animation editor.
internal sealed partial class WadEditPlan
{
    private static readonly (AnimationRepairs Repair, WadAnimationFix Fix)[] s_repairs =
    [
        (AnimationRepairs.EndFrame, WadAnimationFix.EndFrame),
        (AnimationRepairs.NextAnimation, WadAnimationFix.NextAnimation),
        (AnimationRepairs.NextFrame, WadAnimationFix.NextFrame),
        (AnimationRepairs.StateChangeFrames, WadAnimationFix.StateChangeRanges),
        (AnimationRepairs.StateChangeNextAnimation, WadAnimationFix.StateChangeNextAnimation),
        (AnimationRepairs.StateChangeNextFrame, WadAnimationFix.StateChangeNextFrame),
        (AnimationRepairs.Name, WadAnimationFix.Name)
    ];

    private void Change(int index, EditAnimations change)
    {
        WadMoveableId target = PrepareTarget<EditAnimations, WadMoveableId>(index, change.Slot, "NoObject");

        if (_done.Contains((typeof(SetAnimations), target)))
            throw Refuse(index, "NamedTwice", target);

        WadMoveable edited = WadObjectEdits.CopyMoveable(_next.Moveables[target]);

        try
        {
            foreach (AnimationWork work in change.Work)
                Fit(index, () => Run(index, edited, work, change.MovesFrameLinks));
        }
        catch (ArgumentException exception)
        {
            // An animation would be too long.
            throw new WadEditRefusedException(index, exception.Message);
        }

        Place(edited);
    }

    private void Run(int index, WadMoveable edited, AnimationWork work, bool movesAll)
    {
        switch (work)
        {
            case InsertFrames insert:
                Insert(index, edited, insert, movesAll);
                break;

            case DeleteFrames delete:
                WadAnimation shortened = TakeAnimation(index, edited, delete.Animation, needsFrames: false);
                KeyFrameRange deleted = RequireRange(index, shortened, delete.Animation, delete.Range, minimum: 1);

                Follow(edited, delete.Animation, KeyFrameEdits.Delete(shortened, deleted.First, deleted.Last), movesAll);
                break;

            case MirrorFrames mirror:
                Mirror(index, edited, TakeAnimation(index, edited, mirror.Animation), GetRange(index, edited, mirror.Animation, mirror.Range));
                break;

            case ReverseFrames reverse:
                WadAnimation reversed = TakeAnimation(index, edited, reverse.Animation);
                KeyFrameRange turned = GetRange(index, edited, reverse.Animation, reverse.Range);

                Follow(edited, reverse.Animation, KeyFrameEdits.Reverse(reversed, turned.First, turned.Last), movesAll, movesCommands: true);
                break;

            case SlowDownAnimation slow:
                WadAnimation slowed = TakeAnimation(index, edited, slow.Animation);

                if (slow.Factor < 2)
                    throw new UnfitValueException(nameof(slow.Factor), slow.Factor);

                WadAnimationImport.RequireLength(((slowed.KeyFrames.Count - 1L) * slow.Factor) + 1, slowed.FrameRate);
                Follow(edited, slow.Animation, KeyFrameEdits.Resample(slowed, slow.Factor), movesAll, movesCommands: true);
                break;

            case AddEveryGameFrame add:
                WadAnimation filled = TakeAnimation(index, edited, add.Animation);

                if (filled.FrameRate > 1)
                    _ = KeyFrameEdits.ResampleToGameFrames(filled);

                break;

            case InterpolateFrames interpolate:
                Interpolate(index, edited, interpolate, movesAll);
                break;

            case SplitAnimation split:
                Split(index, edited, TakeAnimation(index, edited, split.Animation), split);
                break;

            case FitCollisionBoxes fit:
                FitBoxes(edited, TakeAnimation(index, edited, fit.Animation), GetRange(index, edited, fit.Animation, fit.Range), fit.Bones);
                break;

            case ImportFrames import:
                Import(index, edited, import);
                break;

            case FixAnimations fix:
                Repair(index, edited, fix);
                break;

            default:
                throw new NotSupportedException($"WadTool does not know the work {work.GetType().Name}.");
        }
    }

    private void Mirror(int index, WadMoveable edited, WadAnimation animation, KeyFrameRange range)
    {
        bool flipsDepth = KeyFrameEdits.MirrorFlipsDepth(animation.KeyFrames);
        IReadOnlyList<int[]> pairs = WadAnimationPoses.GetBonePairs(edited, flipsDepth);

        if (pairs.Count == 0)
            throw new WadEditRefusedException(index, _text["~WadTool.AnimationEditor.MsgNoBonesMirror"]);

        KeyFrameEdits.Mirror(animation, pairs, range.First, range.Last);

        if (flipsDepth)
            Warn(_text["~WadTool.AnimationEditor.MsgBrokenIdentityRotation"]);
        else if (edited.Id != WadMoveableId.Lara && edited.Bones.Count > 3)
            Warn(_text["~WadToolCommands.ExtensionEditMirrorDoubtful"]);
    }

    // Lets what names a game frame of an animation follow its poses. By hand only some of the tools take the commands along.
    private void Follow(WadMoveable edited, int number, GameFrameMap map, bool movesAll, bool movesCommands = false)
    {
        WadAnimation animation = edited.Animations[number];

        if (movesAll || movesCommands)
            AnimationFrameLinks.MoveCommands(animation, map);

        if (!movesAll)
            return;

        if (AnimationFrameLinks.MoveRanges(animation, map) is > 0 and var emptied)
            Warn(_text.Format("~WadToolCommands.ExtensionEditRangesEmptied", number, emptied));

        _ = MoveLinks(edited, other => AnimationFrameLinks.MoveLinks(other, number, map));
    }

    private void Insert(int index, WadMoveable edited, InsertFrames change, bool movesAll)
    {
        WadAnimation animation = TakeAnimation(index, edited, change.Animation, needsFrames: false);

        if (change.KeyFrame < 0 || change.KeyFrame > animation.KeyFrames.Count)
            throw new UnfitValueException(nameof(change.KeyFrame), change.KeyFrame);

        if (change.Frames.Count == 0)
            throw new UnfitValueException(nameof(change.Frames), 0);

        WadAnimationImport.RequireLength((long)animation.KeyFrames.Count + change.Frames.Count, animation.FrameRate);

        WadKeyFrame[] keyFrames = [.. new AnimationWriter(edited.Bones.Count, _wad.GameVersion, []).CreateKeyFrames(change.Frames, animation)];

        Follow(edited, change.Animation, KeyFrameEdits.Insert(animation, change.KeyFrame, keyFrames), movesAll);
    }

    private void Interpolate(int index, WadMoveable edited, InterpolateFrames change, bool movesAll)
    {
        WadAnimation animation = TakeAnimation(index, edited, change.Animation);
        int count = animation.KeyFrames.Count;
        bool closesLoop = change.Last == 0 && change.First == count - 1 && count > 1;

        if (!closesLoop)
            RequireRange(index, animation, change.Animation, new KeyFrameRange(change.First, change.Last), minimum: 2);

        if (change.Count < 0)
            throw new UnfitValueException(nameof(change.Count), change.Count);

        WadAnimationImport.RequireLength(count + (long)change.Count - (closesLoop ? 0 : change.Last - change.First - 1), animation.FrameRate);
        Follow(edited, change.Animation, KeyFrameEdits.Interpolate(animation, change.First, change.Last, change.Count), movesAll);
    }

    private void Split(int index, WadMoveable edited, WadAnimation first, SplitAnimation change)
    {
        if (change.KeyFrame <= 0 || change.KeyFrame >= first.KeyFrames.Count - 1)
            throw Refuse(index, "NoSplit", change.KeyFrame.ToString());

        int cut = AnimationSplit.GetCut(first, change.KeyFrame);
        int secondIndex = edited.Animations.Count;
        WadAnimation second = first.Clone();

        second.Name = change.SecondName ?? first.Name + AnimationSplit.SecondNameSuffix;
        AnimationSplit.Divide(first, change.KeyFrame, second);
        edited.Animations.Add(second);

        _ = MoveLinks(edited, animation => AnimationSplit.MoveLinks(animation, change.Animation, secondIndex, cut));
    }

    private void FitBoxes(WadMoveable edited, WadAnimation animation, KeyFrameRange range, IReadOnlyList<int>? bones)
    {
        foreach (int bone in bones ?? [])
        {
            if (bone < 0 || bone >= edited.Bones.Count)
                throw new UnfitValueException(nameof(FitCollisionBoxes.Bones), bone);
        }

        List<WadKeyFrame> keyFrames = animation.KeyFrames.GetRange(range.First, range.Last - range.First + 1);
        IReadOnlyList<BoundingBox> boxes = WadAnimationPoses.CalculateBoxes(_next, edited, keyFrames, bones);

        for (int i = 0; i < boxes.Count; i++)
            keyFrames[i].BoundingBox = boxes[i];
    }

    private void Import(int index, WadMoveable edited, ImportFrames change)
    {
        WadAnimation animation = TakeAnimation(index, edited, change.Animation, needsFrames: false);
        bool hasTiming = change.Source.IsComplete;

        if (change.Source.Animation.Frames.Count == 0)
            throw new UnfitValueException(nameof(MoveableAnimation.Frames), 0);

        WadAnimation source = new AnimationWriter(edited.Bones.Count, _wad.GameVersion, []).Create(GetTaken(change.Source, keepsBoxes: !hasTiming && animation.KeyFrames.Count > 0), null);

        WadAnimationImport.RequireLength(animation, source, hasTiming);

        KeyFrameImportReport report = KeyFrameImport.Import(animation, source, hasTiming);
        bool linksMoved = MoveLinks(edited, other => AnimationFrameLinks.MoveLinks(other, change.Animation, report.Map));

        foreach (string note in WadAnimationImport.Describe(report, linksMoved))
            Warn(note);
    }

    // What an import takes over of an animation: the key frames, and from a whole animation also the timing. The rest cannot be wrong for this wad.
    private static MoveableAnimation GetTaken(FileAnimation source, bool keepsBoxes)
    {
        MoveableAnimation animation = source.Animation;
        var taken = new MoveableAnimation(string.Empty, keepsBoxes ? [.. animation.Frames.Select(static frame => frame with { CollisionBox = default })] : animation.Frames);

        return source.IsComplete ? taken with { FrameRate = animation.FrameRate, EndFrame = animation.EndFrame } : taken;
    }

    private void Repair(int index, WadMoveable edited, FixAnimations change)
    {
        int[] numbers = change.Animations is { } chosen ? [.. chosen.Distinct()] : [.. Enumerable.Range(0, edited.Animations.Count)];

        foreach (int number in numbers)
            _ = TakeAnimation(index, edited, number, needsFrames: false);

        _ = WadAnimationFixer.Fix(edited.Animations, numbers, [.. s_repairs.Where(pair => change.Repairs.HasFlag(pair.Repair)).Select(static pair => pair.Fix)], _wad.GameVersion, edited.Id.TypeId);
    }

    // Puts a copy of an animation into the list, which the work can change.
    private WadAnimation TakeAnimation(int index, WadMoveable edited, int number, bool needsFrames = true)
    {
        if (number < 0 || number >= edited.Animations.Count)
            throw Refuse(index, "NoAnimation", number.ToString());

        WadAnimation animation = edited.Animations[number] = edited.Animations[number].Clone();

        // The tools turn each bone of each key frame.
        if (needsFrames && (animation.KeyFrames.Count == 0 || animation.KeyFrames.Exists(keyFrame => keyFrame.Angles.Count != edited.Bones.Count)))
            throw Refuse(index, "NoFrames", number.ToString());

        return animation;
    }

    private KeyFrameRange GetRange(int index, WadMoveable edited, int number, KeyFrameRange? range)
    {
        WadAnimation animation = edited.Animations[number];

        return range is { } chosen ? RequireRange(index, animation, number, chosen, minimum: 1) : new KeyFrameRange(0, animation.KeyFrames.Count - 1);
    }

    private KeyFrameRange RequireRange(int index, WadAnimation animation, int number, KeyFrameRange range, int minimum)
        => range.First >= 0 && range.Last < animation.KeyFrames.Count && range.Last - range.First >= minimum - 1
            ? range
            : throw new WadEditRefusedException(index, _text.Format("~WadToolCommands.ExtensionEditNoRange", number, range.First, range.Last));

    // Lets the links of all animations of a moveable follow.
    private static bool MoveLinks(WadMoveable edited, Func<WadAnimation, bool> move)
    {
        bool moved = false;

        for (int i = 0; i < edited.Animations.Count; i++)
        {
            WadAnimation copy = WadAnimationEdits.CopyLinks(edited.Animations[i]);

            if (!move(copy))
                continue;

            edited.Animations[i] = copy;
            moved = true;
        }

        return moved;
    }

    private void Warn(string text)
    {
        if (!_warnings.Contains(text))
            _warnings.Add(text);
    }
}
