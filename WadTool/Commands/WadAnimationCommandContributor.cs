#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData.Analysis.WadValidation;
using TombLib.Wad;
using TombLib.Workbench.Commands;
using TombLib.WPF.Services.Abstract;
using WadTool.Operations;
using WadTool.Sessions;

namespace WadTool.Commands;

/// <summary>
/// Gives the command host the commands that do what the Frames and Animations menus of the animation editor do, by id and without a dialog: the key frames of an animation, the tools over
/// whole animations, the bounding boxes, and the export and the import of numbered files.
/// </summary>
/// <remarks>The rules of <see cref="WadContentCommandContributor"/> hold here too. What names a frame of an animation (its commands, state changes and the links of others) follows each edit.</remarks>
/// <param name="workspace">The open wads, which tell whether a change still has to be saved.</param>
/// <param name="content">Finds the objects of the open wads.</param>
/// <param name="animations">Changes, writes and reads the animations.</param>
/// <param name="text">The texts of the titles, categories and descriptions.</param>
public sealed class WadAnimationCommandContributor(
    IWadWorkspace workspace,
    WadContentService content,
    WadAnimationService animations,
    ILocalizationService text) : ICommandContributor
{
    /// <inheritdoc />
    public string Contributor => "wadtool.animations";

    /// <inheritdoc />
    public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
    {
        // The key frames.
        yield return Create<GetKeyFramesArguments, KeyFramePage>(WadToolCommandIds.AnimationGetFrames, CommandKind.Query, "AnimationGetFrames", GetKeyFrames);
        yield return Create<SetKeyFramesArguments, KeyFrameEditResult>(WadToolCommandIds.AnimationSetFrames, CommandKind.Action, "AnimationSetFrames", SetKeyFrames);
        yield return Create<InsertKeyFramesArguments, KeyFrameEditResult>(WadToolCommandIds.AnimationInsertFrames, CommandKind.Action, "AnimationInsertFrames", InsertKeyFrames);
        yield return Create<DeleteKeyFramesArguments, KeyFrameEditResult>(WadToolCommandIds.AnimationDeleteFrames, CommandKind.Action, "AnimationDeleteFrames", DeleteKeyFrames);
        yield return Create<InterpolateKeyFramesArguments, KeyFrameEditResult>(WadToolCommandIds.AnimationInterpolateFrames, CommandKind.Action, "AnimationInterpolateFrames", InterpolateKeyFrames);

        // The tools over whole animations.
        yield return Create<ResampleAnimationArguments, KeyFrameEditResult>(WadToolCommandIds.AnimationResample, CommandKind.Action, "AnimationResample", Resample);
        yield return Create<KeyFrameRangeArguments, KeyFrameEditResult>(WadToolCommandIds.AnimationMirror, CommandKind.Action, "AnimationMirror", Mirror);
        yield return Create<KeyFrameRangeArguments, KeyFrameEditResult>(WadToolCommandIds.AnimationReverse, CommandKind.Action, "AnimationReverse", Reverse);
        yield return Create<SplitAnimationArguments, SplitAnimationResult>(WadToolCommandIds.AnimationSplit, CommandKind.Action, "AnimationSplit", Split);
        yield return Create<FixAnimationsArguments, FixAnimationsResult>(WadToolCommandIds.AnimationFix, CommandKind.Action, "AnimationFix", Fix);
        yield return Create<SetBoundingBoxesArguments, SetBoundingBoxesResult>(WadToolCommandIds.AnimationSetBoundingBoxes, CommandKind.Action, "AnimationSetBoundingBoxes", SetBoundingBoxes);

        // The files.
        yield return Create<ExportAnimationsArguments, ExportAnimationsResult>(WadToolCommandIds.AnimationExport, CommandKind.Action, "AnimationExport", Export);
        yield return Create<ImportAnimationBatchArguments, ImportAnimationBatchResult>(WadToolCommandIds.AnimationImportBatch, CommandKind.Action, "AnimationImportBatch", ImportBatch);
    }

    private KeyFramePage GetKeyFrames(GetKeyFramesArguments arguments)
    {
        var area = WadAnswers.ParseArea(arguments.Area);
        var moveable = content.RequireMoveable(area, WadAnswers.ToId(arguments.Id));

        WadAnimationEdits.RequireIndex(moveable, arguments.Index);

        return KeyFrameAnswers.Describe(area, moveable, arguments.Index, arguments.Offset, arguments.Limit, arguments.Bones);
    }

    private KeyFrameEditResult SetKeyFrames(SetKeyFramesArguments arguments)
    {
        var target = Target(arguments.Id, arguments.Index, arguments.Fingerprint, arguments.FramesFingerprint);
        var changes = WadAnswers.Required(arguments.Frames, "frames")
            .Select(static frame => WadAnswers.Required(frame, "frames"))
            .Select(static frame => (frame.Frame ?? throw new ArgumentException("Every key frame to change needs its index in frame."), KeyFrameAnswers.ToChange(frame)))
            .ToList();

        return Describe(target, animations.SetKeyFrames(target, changes));
    }

    private KeyFrameEditResult InsertKeyFrames(InsertKeyFramesArguments arguments)
    {
        var target = Target(arguments.Id, arguments.Index, arguments.Fingerprint, arguments.FramesFingerprint);

        var outcome = (arguments.Count, arguments.Frames, arguments.CopyFrom) switch
        {
            ({ } count, null, null) => animations.InsertKeyFrames(target, arguments.At, count),
            (null, { } frames, null) => animations.InsertKeyFrames(target, arguments.At, [.. frames.Select(static frame => KeyFrameAnswers.ToChange(WadAnswers.Required(frame, "frames")))]),
            (null, null, { } source) => animations.InsertKeyFrames(
                target,
                arguments.At,
                new KeyFrameSource(WadAnswers.ParseArea(source.Area), WadAnswers.ToId(source.Id, "copyFrom.id"), source.Index, source.First, source.Last)),
            _ => throw new ArgumentException("Give exactly one of count, frames and copyFrom.")
        };

        return Describe(target, outcome);
    }

    private KeyFrameEditResult DeleteKeyFrames(DeleteKeyFramesArguments arguments)
    {
        var target = Target(arguments.Id, arguments.Index, arguments.Fingerprint, arguments.FramesFingerprint);

        var outcome = (arguments.First, arguments.Last, arguments.EveryNth) switch
        {
            ({ } first, _, null) => animations.DeleteKeyFrames(target, first, arguments.Last),
            (null, null, { } step) => animations.DeleteEveryNthKeyFrame(target, step),
            _ => throw new ArgumentException("Give either first (with last for a range) or everyNth.")
        };

        return Describe(target, outcome);
    }

    private KeyFrameEditResult InterpolateKeyFrames(InterpolateKeyFramesArguments arguments)
    {
        var target = Target(arguments.Id, arguments.Index, arguments.Fingerprint, arguments.FramesFingerprint);

        return Describe(target, animations.InterpolateKeyFrames(target, arguments.First, arguments.Last, arguments.Count));
    }

    private KeyFrameEditResult Resample(ResampleAnimationArguments arguments)
    {
        var target = Target(arguments.Id, arguments.Index, arguments.Fingerprint, arguments.FramesFingerprint);

        var outcome = (arguments.Mode, arguments.Multiplier) switch
        {
            (AnimationResampling.Stretch, { } multiplier) => animations.Stretch(target, multiplier),
            (AnimationResampling.EveryGameFrame, null) => animations.ResampleToGameFrames(target),
            _ => throw new ArgumentException("The mode stretch needs a multiplier, and everyGameFrame takes none.")
        };

        return Describe(target, outcome);
    }

    private KeyFrameEditResult Mirror(KeyFrameRangeArguments arguments)
    {
        var target = Target(arguments.Id, arguments.Index, arguments.Fingerprint, arguments.FramesFingerprint);

        return Describe(target, animations.Mirror(target, arguments.First, arguments.Last));
    }

    private KeyFrameEditResult Reverse(KeyFrameRangeArguments arguments)
    {
        var target = Target(arguments.Id, arguments.Index, arguments.Fingerprint, arguments.FramesFingerprint);

        return Describe(target, animations.Reverse(target, arguments.First, arguments.Last));
    }

    private SplitAnimationResult Split(SplitAnimationArguments arguments)
    {
        var target = Target(arguments.Id, arguments.Index, arguments.Fingerprint, arguments.FramesFingerprint);
        int second = animations.Split(target, arguments.Frame, arguments.Name, arguments.Link);
        var (wad, moveable) = Destination(target.Id);

        return new SplitAnimationResult(
            WadAnswers.DescribeAnimation(wad, moveable, target.Index),
            WadAnswers.DescribeAnimation(wad, moveable, second),
            WadAnimationEdits.Fingerprint(moveable),
            moveable.Animations.Count);
    }

    private FixAnimationsResult Fix(FixAnimationsArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);

        // The names are a choice of the user in the fixer: nothing is broken about another name.
        var fixes = arguments.Fixes ?? [.. Enum.GetValues<WadAnimationFix>().Where(static fix => fix is not WadAnimationFix.Name)];
        var changed = animations.Fix(id, arguments.Fingerprint, arguments.Indices, fixes);

        return new FixAnimationsResult(changed, WadAnimationEdits.Fingerprint(Destination(id).Moveable));
    }

    private SetBoundingBoxesResult SetBoundingBoxes(SetBoundingBoxesArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);
        var change = BoxChange(arguments);
        var outcome = animations.SetBoxes((id, arguments.Index, arguments.Fingerprint, arguments.FramesFingerprint), arguments.First, arguments.Last, change);
        var (_, moveable) = Destination(id);
        IReadOnlyList<WadAnimation> changed = arguments.Index is { } index ? [moveable.Animations[index]] : moveable.Animations;

        return new SetBoundingBoxesResult(
            outcome.Changed,
            changed.Count,
            WadAnimationEdits.Fingerprint(moveable),
            arguments.Index is null ? null : WadKeyFrameEdits.Fingerprint(changed[0]),
            KeyFrameAnswers.Enclose(changed.SelectMany(static animation => animation.KeyFrames).Select(static keyFrame => keyFrame.BoundingBox)));
    }

    private static Func<Wad2, WadMoveable, IReadOnlyList<WadKeyFrame>, IReadOnlyList<BoundingBox>> BoxChange(SetBoundingBoxesArguments arguments)
    {
        if (arguments.Bones is not null && arguments.Action is not BoundingBoxAction.Calculate)
            throw new ArgumentException("The argument bones is only for calculate.");

        if (arguments.Box is not null != arguments.Action is BoundingBoxAction.Set)
            throw new ArgumentException("The action set needs the argument box, and no other action takes it.");

        if (arguments.GrowBy is not null != arguments.Action is BoundingBoxAction.Grow)
            throw new ArgumentException("The action grow needs the argument growBy, and no other action takes it.");

        switch (arguments.Action)
        {
            case BoundingBoxAction.Calculate:
                return (wad, moveable, keyFrames) =>
                {
                    KeyFrameAnswers.RequireBones(arguments.Bones, moveable.Bones.Count);

                    if (arguments.Bones is { Count: 0 })
                        throw new ArgumentException("Name at least one bone, or use the action clear for an empty box.");

                    return WadAnimationPoses.CalculateBoxes(wad, moveable, keyFrames, arguments.Bones);
                };

            case BoundingBoxAction.Set when arguments.Box is { } box:
                var given = KeyFrameAnswers.ToBox(box);

                WadKeyFrameEdits.RequireBox(given);

                return (_, _, keyFrames) => [.. Enumerable.Repeat(given, keyFrames.Count)];

            case BoundingBoxAction.Grow when arguments.GrowBy is { } distance:
                var value = new Vector3(distance.X, distance.Y, distance.Z);

                return (_, _, keyFrames) => [.. keyFrames.Select(keyFrame => keyFrame.BoundingBox.Inflate(value))];

            default:
                return static (_, _, keyFrames) => new BoundingBox[keyFrames.Count];
        }
    }

    private ExportAnimationsResult Export(ExportAnimationsArguments arguments)
    {
        var area = WadAnswers.ParseArea(arguments.Area);
        var id = WadAnswers.ToId(arguments.Id);

        if (string.IsNullOrWhiteSpace(arguments.Path) == string.IsNullOrWhiteSpace(arguments.Folder))
            throw new ArgumentException("Give either path (one animation) or folder.");

        if (string.IsNullOrWhiteSpace(arguments.Path))
        {
            var files = animations.ExportBatch(area, id, arguments.Indices, arguments.Fingerprint, arguments.Folder, arguments.Overwrite);

            return new ExportAnimationsResult([.. files.Select(static file => new AnimationFilePath(file.Index, file.File))]);
        }

        if (arguments.Indices is not { Count: 1 } indices)
            throw new ArgumentException("A path takes exactly one animation: name its index in indices, or give a folder.");

        return new ExportAnimationsResult([new AnimationFilePath(indices[0], animations.Export(area, id, indices[0], arguments.Fingerprint, arguments.Path, arguments.Overwrite))]);
    }

    private ImportAnimationBatchResult ImportBatch(ImportAnimationBatchArguments arguments)
    {
        var id = WadAnswers.ToId(arguments.Id);
        var outcome = animations.ImportBatch(id, arguments.Folder, arguments.FillMissing, arguments.Fingerprint);
        var (_, moveable) = Destination(id);

        return new ImportAnimationBatchResult(
            [.. outcome.Imported.Select(static file => new AnimationFilePath(file.Index, file.File))],
            [.. outcome.Skipped.Select(static file => new SkippedAnimationFile(file.File, file.Reason))],
            outcome.Filled,
            WadAnimationEdits.Fingerprint(moveable),
            moveable.Animations.Count,
            [.. outcome.Warnings.Take(KeyFrameAnswers.MaxWarnings)],
            Math.Max(outcome.Warnings.Count - KeyFrameAnswers.MaxWarnings, 0));
    }

    private static AnimationTarget Target(WadObjectIdArgument id, int index, string? fingerprint, string? framesFingerprint)
        => new(WadAnswers.ToId(id), index, fingerprint, framesFingerprint);

    private KeyFrameEditResult Describe(AnimationTarget target, AnimationEditOutcome outcome)
    {
        var (wad, moveable) = Destination(target.Id);

        return new KeyFrameEditResult(
            WadAnswers.DescribeAnimation(wad, moveable, target.Index),
            WadAnimationEdits.Fingerprint(moveable),
            WadKeyFrameEdits.Fingerprint(moveable.Animations[target.Index]),
            outcome.Changed,
            outcome.Warnings);
    }

    private (Wad2 Wad, WadMoveable Moveable) Destination(IWadObjectId id)
        => (content.RequireWad(WadArea.Destination), content.RequireMoveable(WadArea.Destination, id));

    private CommandDescriptor Create<TArguments, TResult>(string id, CommandKind kind, string titleKey, Func<TArguments, TResult> run)
        => WadAnswers.CreateCommand(text, workspace, id, kind, titleKey, "CategoryAnimation", run);
}
