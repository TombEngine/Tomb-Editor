using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using TestSupport;
using TombLib.Extensions;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.WPF.CustomControls;
using WadTool.ExtensionHosting;
using WadTool.Extensions;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Operations;
using WadTool.Tests.Characterization;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// The tools of the animation editor and the files of animations, as an extension uses them.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class AnimationToolEditsTests
{
    private static readonly WadSlot s_moveable = new(WadObjectKind.Moveable, WadFixture.RichMoveableId);

    private readonly string _folder = Directory.CreateTempSubdirectory("wad-animations-").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, true);

    [TestMethod]
    public async Task EachTool_IsAsInTheEditor()
    {
        string file = Path.Combine(_folder, "Stand.anim");
        FileAnimation stand;
        MoveableAnimation walk;

        using (ToolScope scope = Open())
        {
            WadModels models = CreateModels(scope);

            await models.ExportAnimationAsync(WadPlace.Destination, s_moveable, 0, file);
            stand = (await models.ReadAnimationsAsync(file))[0];
            walk = WadObjectReader.Read(scope.Wads.Destination.Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Animations[1]);
        }

        Assert.IsTrue(stand.IsComplete);

        (string Name, int Animation, KeyFrameRange? Range, Action<AnimationEditorWindowViewModel> ByHand, AnimationWork Work)[] tools =
        [
            ("mirror", 0, null, static editor => editor.FrameTools.MirrorCommand.Execute(null), new MirrorFrames(0)),
            ("mirror some", 1, new(1, 2), static editor => editor.FrameTools.MirrorCommand.Execute(null), new MirrorFrames(1) { Range = new(1, 2) }),
            ("reverse", 1, null, static editor => editor.FrameTools.ReverseCommand.Execute(null), new ReverseFrames(1)),
            ("reverse some", 1, new(1, 4), static editor => editor.FrameTools.ReverseCommand.Execute(null), new ReverseFrames(1) { Range = new(1, 4) }),
            ("slow down", 1, null, static editor => Type("3", () => editor.FrameTools.ResampleAnimationCommand.Execute(null)), new SlowDownAnimation(1, 3)),
            ("every game frame", 2, null, static editor => editor.FrameTools.ResampleAnimationToFramerateCommand.Execute(null), new AddEveryGameFrame(2)),
            ("interpolate", 1, new(1, 4), static editor => Type("5", () => editor.FrameTools.InterpolateCommand.Execute(null)), new InterpolateFrames(1, 1, 4, 5)),
            ("close the loop", 1, new(5, 5), static editor => Type("2", () => editor.FrameTools.InterpolateCommand.Execute(null)), new InterpolateFrames(1, 5, 0, 2)),
            ("split", 1, new(2, 2), static editor => editor.ListTools.SplitAnimationCommand.Execute(null), new SplitAnimation(1, 2)),
            ("delete some", 1, new(1, 2), static editor => Agree(() => editor.FrameTools.DeleteFrameCommand.Execute(null)), new DeleteFrames(1, new(1, 2))),
            ("insert", 1, new(2, 2), static editor => Type("2", () => editor.FrameTools.InsertFramesAfterCurrentCommand.Execute(null)), new InsertFrames(1, 3, [walk.Frames[2], walk.Frames[2]])),
            ("boxes", 1, null, static editor => editor.BoundingBox.CalcBoundingBoxCommand.Execute(null), new FitCollisionBoxes(1)),
            ("boxes of some", 1, new(2, 3), static editor => CheckBones(editor, 1, 3), new FitCollisionBoxes(1) { Range = new(2, 3), Bones = [1, 3] }),
            ("frames of a file", 2, null, editor => Browse(file, () => editor.Files.ImportFramesCommand.Execute(null)), new ImportFrames(2, stand))
        ];

        List<List<WadAnimation>> byHand = [];

        AnimationEditorInWindow.Run((editor, view, _) =>
        {
            AnimationTrackBar timeline = InputWindow.Find<AnimationTrackBar>(view).Single();

            foreach (var tool in tools)
            {
                editor.Select(tool.Animation);

                if (tool.Range is { } range)
                {
                    timeline.SelectionStart = range.First;
                    timeline.SelectionEnd = range.Last;
                    timeline.Value = range.First;
                }
                else
                    timeline.ResetSelection();

                string before = editor.Editor.Describe();

                tool.ByHand(editor);
                byHand.Add([.. editor.Editor.Animations.Select(editor.Editor.GetSavedAnimation)]);
                Assert.AreNotEqual(before, editor.Editor.Describe(), tool.Name);
                editor.UndoCommand.Execute(null);
                Assert.AreEqual(before, editor.Editor.Describe(), tool.Name);
            }
        });

        foreach ((var tool, List<WadAnimation> expected) in tools.Zip(byHand))
        {
            using ToolScope scope = Open();
            string before = WadTextDump.Dump(scope.Wads.Destination);

            WadEditOutcome outcome = Apply(scope, tool.Work);

            Assert.AreEqual(OutcomeKind.Done, outcome.Kind, $"{tool.Name}: {outcome.Reason}");
            AssertSame(expected, scope.Wads.Destination.Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Animations, tool.Name);
            UndoRedo.AssertExact(scope, before);
        }
    }

    [TestMethod]
    public void WhatNamesAFrame_FollowsItsPose_WhenItIsAsked()
    {
        // Walk has the key frames 0 to 5 at the frame rate 1, sounds at 3 and 2, and state changes from 1 to 3, 4 to 5 and 0 to 2. Stand and its own links lead to it.
        MoveableFrame frame = WadObjectReader.Read(WadFixture.Create().Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Animations[1]).Frames[0];

        AssertMoved("Insert", new InsertFrames(1, 2, [frame, frame]), new(8, [5, 4], [(1, 5), (6, 7), (0, 4)], (6, 6, 7), 0));
        AssertMoved("Delete", new DeleteFrames(1, new(0, 1)), new(4, [1, 0], [(0, 1), (2, 3), (0, 0)], (2, 2, 3), 0));
        AssertMoved("Delete a whole range", new DeleteFrames(1, new(4, 5)), new(4, [3, 2], [(1, 3), (3, 3), (0, 2)], (3, 3, 3), 1));
        AssertMoved("Interpolate", new InterpolateFrames(1, 0, 1, 2), new(8, [5, 4], [(3, 5), (6, 7), (0, 4)], (6, 6, 7), 0));
        AssertMoved("Slow down", new SlowDownAnimation(1, 2), new(11, [6, 4], [(2, 6), (8, 10), (0, 4)], (8, 8, 10), 0));
        AssertMoved("Reverse", new ReverseFrames(1), new(6, [2, 3], [(2, 4), (0, 1), (3, 5)], (4, 4, 5), 0));

        static void AssertMoved(string name, AnimationWork work, Moved expected)
        {
            using ToolScope scope = Open(), plainScope = Open();
            List<WadAnimation> animations = GetAnimations(scope);

            foreach (ToolScope each in new[] { scope, plainScope })
            {
                (GetAnimations(each)[0].NextAnimation, GetAnimations(each)[0].NextFrame) = (1, 4);
                GetAnimations(each)[2].StateChanges.Add(new WadStateChange { StateId = 1, Dispatches = { new WadAnimDispatch(0, 1, 1, 4) { NextHighFrame = 5 } } });
            }

            string before = WadTextDump.Dump(scope.Wads.Destination);
            WadEditOutcome outcome = scope.CreateEdits("Animator").Apply("Move", new EditAnimations(s_moveable, [work]) { MovesFrameLinks = true });

            Assert.AreEqual(OutcomeKind.Done, outcome.Kind, $"{name}: {outcome.Reason}");

            animations = GetAnimations(scope);
            Moved moved = Read(animations, outcome);

            Assert.AreEqual((expected.Count, expected.Links, expected.Warnings), (moved.Count, moved.Links, moved.Warnings), name);
            CollectionAssert.AreEqual(expected.Commands, moved.Commands, $"{name}: {string.Join(", ", moved.Commands)}");
            CollectionAssert.AreEqual(expected.Ranges, moved.Ranges, $"{name}: {string.Join(", ", moved.Ranges)}");
            UndoRedo.AssertExact(scope, before);

            // Without it, only the tools that move the commands by hand do, and nothing else follows.
            outcome = Apply(plainScope, work);
            moved = Read(GetAnimations(plainScope), outcome);

            CollectionAssert.AreEqual(work is SlowDownAnimation or ReverseFrames ? expected.Commands : [3, 2], moved.Commands, name);
            CollectionAssert.AreEqual(new[] { (1, 3), (4, 5), (0, 2) }, moved.Ranges, name);
            Assert.AreEqual(((4, 4, 5), 0), (moved.Links, moved.Warnings), name);
        }

        static List<WadAnimation> GetAnimations(ToolScope scope)
            => scope.Wads.Destination.Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Animations;

        static Moved Read(List<WadAnimation> animations, WadEditOutcome outcome)
        {
            WadAnimDispatch link = animations[2].StateChanges[^1].Dispatches[0];

            return new(
                animations[1].KeyFrames.Count,
                [.. animations[1].AnimCommands.Where(static command => command.FrameBased).Select(static command => (int)command.Parameter1)],
                [.. animations[1].StateChanges.SelectMany(static change => change.Dispatches).Select(static dispatch => ((int)dispatch.InFrame, (int)dispatch.OutFrame))],
                (animations[0].NextFrame, link.NextLowFrame, link.NextHighFrame),
                outcome.Warnings.Count);
        }
    }

    [TestMethod]
    public void ARepair_LeavesNoProblem_AndSeveralToolsAreOneStep()
    {
        using ToolScope scope = Open();
        Wad2 wad = scope.Wads.Destination;
        List<WadAnimation> animations = wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Animations;

        Assert.AreEqual(OutcomeKind.Unchanged, Apply(scope, new FixAnimations(AnimationRepairs.EndFrame) { Animations = [0] }).Kind);

        animations[0].EndFrame = 900;
        animations[0].NextAnimation = 77;
        animations[1].StateChanges[0].Dispatches[0].NextAnimation = 50;
        animations[2].Name = "Other";

        OpenWads wads = ActivatorUtilities.CreateInstance<OpenWads>(scope.Services, scope.CreateNotices());
        Assert.IsTrue(FindProblems(wads).Count(static problem => problem.Kind is "EndFramePastFrames" or "NextAnimationMissing" or "StateChangeNextAnimationMissing") >= 3);

        string before = WadTextDump.Dump(wad);
        WadEditOutcome outcome = Apply(scope, new FixAnimations(AnimationRepairs.AllLinksAndFrames), new MirrorFrames(0), new SplitAnimation(1, 3) { SecondName = "Rest" }, new ReverseFrames(3));

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.IsFalse(FindProblems(wads).Any(static problem => problem.Kind.Contains("Next") || problem.Kind.Contains("Frames")), string.Join(Environment.NewLine, FindProblems(wads)));
        CollectionAssert.AreEqual(new[] { "Stand", "Walk", "Other", "Rest" }, wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Animations.ConvertAll(static animation => animation.Name));
        Assert.AreEqual(1, outcome.Warnings.Count, "The mirror can be wrong for this model.");
        UndoRedo.AssertExact(scope, before);

        static IReadOnlyList<ObjectProblem> FindProblems(OpenWads wads)
            => wads.FindProblemsAsync(WadPlace.Destination, [s_moveable]).GetAwaiter().GetResult()!;
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void WhatAnImportOfFramesDoesNotTakeOver_CanBeAnything(bool isComplete)
    {
        using ToolScope scope = Open(), plainScope = Open();
        MoveableAnimation plain = WadObjectReader.Read(scope.Wads.Destination.Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Animations[0]);

        // A shipped wad has an animation with such a next frame.
        MoveableAnimation odd = plain with
        {
            Name = null!, State = -1, NextAnimation = 70000, NextFrame = 52822, BlendFrames = -1, StartSpeed = float.NaN, EndSpeed = float.PositiveInfinity, StartSideSpeed = float.NaN, EndSideSpeed = float.NaN,
            Blending = new BlendCurve(new Vector2(float.NaN), Vector2.One), RootMotion = (RootMotion)0x4000, StateChanges = [new AnimationStateChange(-1, -1, -1, -1, -1)], Commands = [new UnknownCommand(99, 1, 2, 3)]
        };

        // A file with nothing but the movement has no timing and no boxes that count.
        if (!isComplete)
        {
            var nowhere = new WadBox(new Vector3(float.NaN), new Vector3(float.NaN));

            odd = odd with { FrameRate = 0, EndFrame = -5, Frames = [.. odd.Frames.Select(frame => frame with { CollisionBox = nowhere })] };
        }

        string before = WadTextDump.Dump(scope.Wads.Destination);
        WadEditOutcome outcome = Apply(scope, new ImportFrames(2, new FileAnimation(odd) { IsComplete = isComplete }));

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual(OutcomeKind.Done, Apply(plainScope, new ImportFrames(2, new FileAnimation(plain) { IsComplete = isComplete })).Kind);
        Assert.AreEqual(WadTextDump.Dump(plainScope.Wads.Destination), WadTextDump.Dump(scope.Wads.Destination));
        UndoRedo.AssertExact(scope, before);

        // The timing of a whole animation goes over, so it has to fit.
        if (isComplete)
        {
            Assert.AreEqual(RefusalKind.NotPossible, Apply(scope, new ImportFrames(1, new FileAnimation(plain with { FrameRate = 0 }) { IsComplete = true })).Refusal);
            Assert.AreEqual(RefusalKind.NotPossible, Apply(scope, new ImportFrames(1, new FileAnimation(plain with { EndFrame = -1 }) { IsComplete = true })).Refusal);
        }
    }

    [TestMethod]
    public void WhatTheToolsCannotDo_IsRefusedAndNothingIsDone()
    {
        using ToolScope scope = Open();
        Wad2 wad = scope.Wads.Destination;
        string before = WadTextDump.Dump(wad);
        var frames = new FileAnimation(new MoveableAnimation("Two bones", [new MoveableFrame(Vector3.Zero, [Vector3.Zero, Vector3.Zero])]));

        AnimationWork[] wrong =
        [
            new MirrorFrames(3), new MirrorFrames(-1), new MirrorFrames(0) { Range = new(2, 4) }, new ReverseFrames(0) { Range = new(2, 1) }, new SlowDownAnimation(0, 1),
            new SlowDownAnimation(0, int.MaxValue), new InterpolateFrames(0, 1, 1, 2), new InterpolateFrames(0, 2, 0, 2), new InterpolateFrames(0, 0, 1, -1), new InterpolateFrames(0, 0, 1, int.MaxValue),
            new SplitAnimation(0, 0), new SplitAnimation(0, 3), new FitCollisionBoxes(0) { Bones = [4] }, new FitCollisionBoxes(0) { Range = new(-1, 2) }, new ImportFrames(0, frames),
            new InsertFrames(0, 5, frames.Animation.Frames), new InsertFrames(0, -1, frames.Animation.Frames), new InsertFrames(0, 0, []), new InsertFrames(0, 0, frames.Animation.Frames),
            new DeleteFrames(0, new(2, 4)), new DeleteFrames(0, new(2, 1)), new DeleteFrames(7, new(0, 0)),
            new ImportFrames(0, new FileAnimation(new MoveableAnimation("Empty", []))), new FixAnimations(AnimationRepairs.EndFrame) { Animations = [9] }
        ];

        foreach (AnimationWork work in wrong)
        {
            WadEditOutcome outcome = Apply(scope, new ReverseFrames(1), work);

            Assert.AreEqual((OutcomeKind.Refused, RefusalKind.NotPossible, 0), (outcome.Kind, outcome.Refusal, outcome.RefusedChange), $"{work}: {outcome.Reason}");
            Assert.IsFalse(string.IsNullOrWhiteSpace(outcome.Reason));
        }

        var both = scope.CreateEdits("Animator").Apply("Both", new SetAnimations(s_moveable) { Deleted = [0] }, new EditAnimations(s_moveable, [new ReverseFrames(1)]));
        Assert.AreEqual(RefusalKind.NotPossible, both.Refusal);

        wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Animations[0].KeyFrames.Clear();
        Assert.AreEqual(RefusalKind.NotPossible, Apply(scope, new ReverseFrames(0)).Refusal, "No key frames.");
        wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Animations[0].KeyFrames.AddRange(WadFixture.Create().Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Animations[0].KeyFrames);

        Assert.AreEqual(before, WadTextDump.Dump(wad));
    }

    [TestMethod]
    public async Task AModelFile_BringsTheChosenAnimationsBack()
    {
        using ToolScope scope = Open();
        WadModels models = CreateModels(scope);
        Wad2 wad = scope.Wads.Destination;
        string file = Path.Combine(_folder, "Model.gltf");
        List<WadAnimation> old = wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Animations;

        ExportedModel exported = await models.ExportAsync(WadPlace.Destination, s_moveable, file, new ModelFileOptions { Preset = models.ExportPresets[1], Animations = [1, 0] });
        IReadOnlyList<FileAnimation> read = await models.ReadAnimationsAsync(file, new AnimationFileOptions { Preset = "Model of WadTool, original TR scale" });

        Assert.AreEqual((2, 2), (exported.AnimationCount, read.Count));
        Assert.IsTrue(read.All(static animation => !animation.IsComplete));

        FileAnimation walk = read.Single(static animation => animation.Animation.Name.Contains("Walk", StringComparison.Ordinal));
        WadEditOutcome outcome = Apply(scope, new ImportFrames(1, walk));
        WadAnimation after = wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Animations[1];

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual((old[1].KeyFrames.Count, old[1].AnimCommands.Count, old[1].EndFrame), (after.KeyFrames.Count, after.AnimCommands.Count, after.EndFrame));
        AssertNear(old[1].KeyFrames[3].Offset, after.KeyFrames[3].Offset, 0.1f, "The scale of the preset.");
        Assert.AreEqual(old[1].KeyFrames[3].BoundingBox, after.KeyFrames[3].BoundingBox, "A model has no boxes.");

        await Assert.ThrowsExceptionAsync<ArgumentException>(() => models.ExportAsync(WadPlace.Destination, s_moveable, file, new ModelFileOptions { Animations = [9] }));
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => models.ReadAnimationsAsync(file, new AnimationFileOptions { Preset = "None" }));
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => models.ReadAnimationsAsync(Path.Combine(_folder, "Song.wav")));
        await Assert.ThrowsExceptionAsync<ArgumentException>(() => models.ExportAnimationAsync(WadPlace.Destination, s_moveable, 0, file));
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => models.ReadAnimationsAsync(Path.Combine(_folder, "Missing.anim")));
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => models.ExportAnimationAsync(WadPlace.Source, s_moveable, 0, Path.Combine(_folder, "Source.anim")));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ATrwFileWithDamagedStateChanges_TellsThatTheyAreLost(bool isDamaged)
    {
        using ToolScope scope = Open();
        string file = Path.Combine(_folder, "Walk.trw");

        // One key frame with one bone, and the count of the state changes, of which the file has none.
        using (var writer = new BinaryWriter(File.Create(file)))
        {
            writer.Write(190);
            writer.Write(5);
            writer.Write(new byte[4]);
            writer.Write((ushort)1);
            writer.Write(new byte[2 + 16 + 4 + 4]);
            writer.Write((ushort)(isDamaged ? 1 : 0));
            writer.Write(new byte[6 + 4 + 2 + 8]);
            writer.Write(1);
            writer.Write(new byte[12 + 6]);
            writer.Write((ushort)1);
            writer.Write(new byte[6]);
        }

        FileAnimation read = (await CreateModels(scope).ReadAnimationsAsync(file))[0];

        Assert.AreEqual((1, true, isDamaged), (read.Animation.Frames.Count, read.IsComplete, read.HasLostStateChanges));
    }

    [TestMethod]
    public async Task AWholeAnimationFile_TakesThePlaceOfAnother()
    {
        using ToolScope scope = Open();
        WadModels models = CreateModels(scope);
        Wad2 wad = scope.Wads.Destination;
        string file = Path.Combine(_folder, "The way up.anim");

        await models.ExportAnimationAsync(WadPlace.Destination, s_moveable, 1, file);

        MoveableAnimation walk = (await models.ReadAnimationsAsync(file))[0].Animation;
        WadEditOutcome outcome = scope.CreateEdits("Animator").Apply("Import", new SetAnimations(s_moveable) { Changed = new Dictionary<int, MoveableAnimation> { [0] = walk } });
        List<WadAnimation> animations = wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Animations;

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual(WadTextDump.DumpAnimation(animations[1]), WadTextDump.DumpAnimation(animations[0]));
        Assert.IsTrue(WadAnimationFiles.WriteXml(animations[1], file + "2"));
        CollectionAssert.AreEqual(File.ReadAllBytes(file + "2"), File.ReadAllBytes(file), "The same file as from the editor.");
    }

    /// <summary>What names a frame of the animation Walk.</summary>
    /// <param name="Count">Its key frames.</param>
    /// <param name="Commands">The frames of its commands.</param>
    /// <param name="Ranges">The frames of its state changes.</param>
    /// <param name="Links">Where the links of the other animations lead to.</param>
    /// <param name="Warnings">The number of warnings.</param>
    private sealed record Moved(int Count, int[] Commands, (int First, int Last)[] Ranges, (int Next, int Low, int High) Links, int Warnings);

    private static WadEditOutcome Apply(ToolScope scope, params AnimationWork[] work)
        => scope.CreateEdits("Animator").Apply("Tools", new EditAnimations(s_moveable, work));

    // The editor keeps the turns in radians while it is open, so the last digits differ.
    private static void AssertSame(IReadOnlyList<WadAnimation> expected, IReadOnlyList<WadAnimation> actual, string name)
    {
        CollectionAssert.AreEqual(expected.Select(DescribeValues).ToArray(), actual.Select(DescribeValues).ToArray(), name);

        foreach ((WadAnimation one, WadAnimation other) in expected.Zip(actual))
        {
            Assert.AreEqual(one.KeyFrames.Count, other.KeyFrames.Count, name);

            foreach ((WadKeyFrame first, WadKeyFrame second) in one.KeyFrames.Zip(other.KeyFrames))
            {
                AssertNear(first.Offset, second.Offset, 0.01f, name);
                AssertNear(first.BoundingBox.Minimum, second.BoundingBox.Minimum, 0.01f, name);
                AssertNear(first.BoundingBox.Maximum, second.BoundingBox.Maximum, 0.01f, name);
                Assert.AreEqual(first.Angles.Count, second.Angles.Count, name);

                foreach ((WadKeyFrameRotation turn, WadKeyFrameRotation otherTurn) in first.Angles.Zip(second.Angles))
                {
                    Vector3 difference = turn.Rotations - otherTurn.Rotations;

                    AssertNear(Vector3.Zero, new Vector3(MathF.IEEERemainder(difference.X, 360.0f), MathF.IEEERemainder(difference.Y, 360.0f), MathF.IEEERemainder(difference.Z, 360.0f)), 0.05f, name);
                }
            }
        }
    }

    private static string DescribeValues(WadAnimation animation)
    {
        WadAnimation values = animation.Clone();
        values.KeyFrames.Clear();

        return WadTextDump.DumpAnimation(values);
    }

    private static void AssertNear(Vector3 expected, Vector3 actual, float distance, string message)
        => Assert.IsTrue(Vector3.Distance(expected, actual) <= distance, $"{message}: {expected} and {actual}");

    private static void CheckBones(AnimationEditorWindowViewModel editor, params int[] bones)
    {
        foreach (MeshBoneItem bone in editor.Skeleton.Bones)
            bone.Checked = bones.Contains(bone.Index);

        editor.BoundingBox.CalcBoundingBoxCommand.Execute(null);
    }

    private static void Type(string text, Action action)
    {
        using var answer = new InputBoxAnswer(text);

        action();
        Assert.IsTrue(answer.WasAsked);
    }

    private static void Agree(Action action)
    {
        using var answer = new MessageBoxAnswer("Yes");

        action();
        Assert.IsNotNull(answer.Text);
    }

    private static void Browse(string file, Action action)
    {
        using var answer = new FileDialogAnswer(file);

        action();
        Assert.IsTrue(answer.WasAsked);
    }

    private static ToolScope Open()
        => new() { Wads = { Destination = WadFixture.Create() } };

    private static WadModels CreateModels(ToolScope scope)
        => ActivatorUtilities.CreateInstance<WadModels>(scope.Services);
}
