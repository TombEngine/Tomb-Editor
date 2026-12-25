using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TestSupport;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Keys;
using WadTool.Commands;
using WadTool.History;
using WadTool.Operations;

namespace WadTool.Tests;

/// <summary>
/// The undo of the destination wad: every command that changes it undoes and redoes through the command host and gives the wad back exactly (compared as the canonical dump of the
/// characterization tests), one run is one step, the unsaved mark follows the history, the history ends with the wad, and a text box keeps its own Ctrl+Z.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolUndoTests
{
    private static readonly WadObjectIdArgument[] s_everything =
    [
        new(WadObjectIdArgument.Moveable, 35), new(WadObjectIdArgument.Moveable, 37), new(WadObjectIdArgument.Moveable, 39),
        new(WadObjectIdArgument.Static, 5), new(WadObjectIdArgument.Static, 6)
    ];

    // The commands that change the wad and have a case below, and those that do not, each with the reason.
    private static readonly Dictionary<string, string> s_notRecorded = new()
    {
        [WadToolCommandIds.FileClearRecent] = "changes the settings, not the wad",
        [WadToolCommandIds.ReferenceUnload] = "unloads the reference level, which is not part of the wad",
        [WadToolCommandIds.WadNew] = "replaces the destination, which ends the history",
        [WadToolCommandIds.WadOpen] = "replaces the destination, which ends the history, or loads the source, which has none",
        [WadToolCommandIds.ReferenceOpen] = "loads the reference level, which is not part of the wad",
        [WadToolCommandIds.WadConvertToTombEngine] = "replaces the destination, which ends the history",
        [WadToolCommandIds.WadSave] = "writes the file and marks the saved point",
        [WadToolCommandIds.MeshExport] = "writes a file, not the wad",
        [WadToolCommandIds.ModelExport] = "writes a file, not the wad",
        [WadToolCommandIds.TextureExport] = "writes a file, not the wad",
        [WadToolCommandIds.AnimationExport] = "writes files, not the wad",
        ["edit.undo"] = "is the undo",
        ["edit.redo"] = "is the redo"
    };

    [TestMethod]
    public void EveryActionThatChangesTheWadUndoesAndRedoesThroughTheHost_AndTheWadIsTheSameAfterEachStep()
    {
        // The imports read files that a case writes first: a mesh that the export wrote, and an image.
        string folder = Directory.CreateTempSubdirectory("WadToolUndoTests").FullName;
        string meshFile = Path.Combine(folder, "mesh.obj");
        string imageFile = Path.Combine(folder, "image.png");
        string animationFile = Path.Combine(folder, "animation.anim");
        var fan = new WadObjectIdArgument(WadObjectIdArgument.Moveable, 470);
        var sequence = new WadObjectIdArgument(WadObjectIdArgument.SpriteSequence, WadFixture.SpriteSequenceId);

        var cases = new (string Id, Action<WadToolTestHost> Arrange, object Arguments)[]
        {
            (WadToolCommandIds.ObjectCreate, _ => { }, new CreateObjectArguments(new(WadObjectIdArgument.Moveable, 50))),
            (WadToolCommandIds.ObjectCopy, host => host.Wads.Source = WadFixture.CreateSource(), new CopyObjectsArguments([new(new(WadObjectIdArgument.Moveable, WadFixture.SourceMoveableId)), new(new(WadObjectIdArgument.Static, WadFixture.SourceStaticId), new(WadObjectIdArgument.Static, 5))], Replace: true)),
            (WadToolCommandIds.ObjectSetLuaProperties, host => AddFan(host), new SetLuaPropertiesArguments(fan, [new("Damage", "500")])),
            (WadToolCommandIds.StaticImport, host => ExportMesh(host, meshFile), new ImportStaticArguments(meshFile, Slot: 50)),
            (WadToolCommandIds.StaticSetProperties, _ => { }, new SetStaticPropertiesArguments(new(WadObjectIdArgument.Static, 5), AmbientLight: 17, Shatter: true, FitCollisionBoxToMesh: true)),
            (WadToolCommandIds.MeshImport, host => ExportMesh(host, meshFile), new ImportMeshArguments(new(WadObjectIdArgument.Static, 6), meshFile)),
            (WadToolCommandIds.ModelResize, _ => { }, new ResizeModelArguments(new(WadObjectIdArgument.Moveable, 35), X: 2.0f, Y: 0.5f)),
            (WadToolCommandIds.TextureReplace, _ => WriteImage(imageFile), new ReplaceTextureArguments(new(WadObjectIdArgument.Static, 5), 0, imageFile)),
            (WadToolCommandIds.AnimationAdd, _ => { }, new AddAnimationArguments(new(WadObjectIdArgument.Moveable, 35), CopyFrom: new(new(WadObjectIdArgument.Moveable, 35), 0))),
            (WadToolCommandIds.AnimationDelete, _ => { }, new DeleteAnimationArguments(new(WadObjectIdArgument.Moveable, 35), 0)),
            (WadToolCommandIds.AnimationSetProperties, _ => { }, new SetAnimationPropertiesArguments(new(WadObjectIdArgument.Moveable, 35), 0, Name: "Renamed", FrameRate: 2, StateId: 3)),
            (WadToolCommandIds.AnimationImport, host => ExportAnimation(host, animationFile), new ImportAnimationArguments(new(WadObjectIdArgument.Moveable, 35), animationFile, Replace: 0)),
            (WadToolCommandIds.AnimationSetStateChanges, _ => { }, new SetStateChangesArguments(new(WadObjectIdArgument.Moveable, 35), 1, [new StateChangeArgument(2, 5, 6, 2, 7)])),
            (WadToolCommandIds.AnimationSetCommands, _ => { }, new SetAnimCommandsArguments(new(WadObjectIdArgument.Moveable, 35), 1, [new AnimCommandArgument("playSound", Frame: 4, SoundId: 12)])),
            (WadToolCommandIds.AnimationSetFrames, _ => { }, new SetKeyFramesArguments(new(WadObjectIdArgument.Moveable, 35), 1, [new KeyFrameValues(2, new KeyFrameOffset(1, 2, 3), Rotations: [new BoneRotation(1, 10, 20, 30)])])),
            (WadToolCommandIds.AnimationInsertFrames, _ => { }, new InsertKeyFramesArguments(new(WadObjectIdArgument.Moveable, 35), 1, At: 2, Count: 2)),
            (WadToolCommandIds.AnimationDeleteFrames, _ => { }, new DeleteKeyFramesArguments(new(WadObjectIdArgument.Moveable, 35), 1, First: 2, Last: 3)),
            (WadToolCommandIds.AnimationInterpolateFrames, _ => { }, new InterpolateKeyFramesArguments(new(WadObjectIdArgument.Moveable, 35), 1, First: 1, Last: 4, Count: 6)),
            (WadToolCommandIds.AnimationResample, _ => { }, new ResampleAnimationArguments(new(WadObjectIdArgument.Moveable, 35), 1, AnimationResampling.Stretch, 2)),
            (WadToolCommandIds.AnimationMirror, _ => { }, new KeyFrameRangeArguments(new(WadObjectIdArgument.Moveable, 35), 1)),
            (WadToolCommandIds.AnimationReverse, _ => { }, new KeyFrameRangeArguments(new(WadObjectIdArgument.Moveable, 35), 1, 1, 4)),
            (WadToolCommandIds.AnimationSplit, _ => { }, new SplitAnimationArguments(new(WadObjectIdArgument.Moveable, 35), 1, 3)),
            (WadToolCommandIds.AnimationFix, host => host.Wads.Destination.Moveables[new WadMoveableId(35)].Animations[2].EndFrame = 900, new FixAnimationsArguments(new(WadObjectIdArgument.Moveable, 35))),
            (WadToolCommandIds.AnimationSetBoundingBoxes, _ => { }, new SetBoundingBoxesArguments(new(WadObjectIdArgument.Moveable, 35), BoundingBoxAction.Calculate)),
            (WadToolCommandIds.AnimationImportBatch, host => ExportAnimation(host, Path.Combine(folder, "0000.anim")), new ImportAnimationBatchArguments(new(WadObjectIdArgument.Moveable, 35), folder)),
            (WadToolCommandIds.SkeletonSetBones, _ => { }, new SetBonesArguments(new(WadObjectIdArgument.Moveable, 35), [new BoneValues(1, "Chest", OffsetY: 300)])),
            (WadToolCommandIds.SkeletonAddBone, _ => { }, new AddBoneArguments(new(WadObjectIdArgument.Moveable, 35), 3, "Hand", OffsetX: 64)),
            (WadToolCommandIds.SkeletonRemoveBone, _ => { }, new RemoveBoneArguments(new(WadObjectIdArgument.Moveable, 35), 3)),
            (WadToolCommandIds.SkeletonMoveBone, host => host.Wads.Destination.Moveables[new WadMoveableId(35)].Bones[1].Mesh.VertexWeights.Clear(), new MoveBoneArguments(new(WadObjectIdArgument.Moveable, 35), 3, 2)),
            (WadToolCommandIds.StaticSetLights, _ => { }, new SetStaticLightsArguments(new(WadObjectIdArgument.Static, 5), [new StaticLight(1, 2, 3)], 30)),
            (WadToolCommandIds.MeshSetFaces, _ => { }, new SetFacesArguments(new(WadObjectIdArgument.Static, 5), Faces: [0], Shine: 20)),
            (WadToolCommandIds.MeshSetVertices, _ => { }, new SetVerticesArguments(new(WadObjectIdArgument.Moveable, 35), Bone: 1, All: true, Glow: 9)),
            (WadToolCommandIds.MeshSetProperties, _ => { }, new SetMeshPropertiesArguments(new(WadObjectIdArgument.Moveable, 35), Skin: true, Hidden: true)),
            (WadToolCommandIds.AnimatedSetsAdd, _ => { }, new AddAnimatedSetArguments([new AnimatedFrameValue(new PixelRectangle(0, 0, 8, 8), new(WadObjectIdArgument.Static, 5), 0)])),
            (WadToolCommandIds.AnimatedSetsEdit, _ => { }, new EditAnimatedSetArguments(0, Name: "Lava", Fps: 4)),
            (WadToolCommandIds.AnimatedSetsRemove, _ => { }, new RemoveAnimatedSetsArguments([0])),
            (WadToolCommandIds.SpriteAdd, _ => WriteImage(imageFile), new AddSpritesArguments(sequence, [imageFile])),
            (WadToolCommandIds.SpriteReplace, _ => WriteImage(imageFile), new ReplaceSpriteArguments(sequence, 0, imageFile)),
            (WadToolCommandIds.SpriteRemove, _ => { }, new RemoveSpritesArguments(sequence, [0])),
            (WadToolCommandIds.SpriteAlign, _ => { }, new AlignSpritesArguments(sequence, [0, 1], 2.0f, WadSprite.HorizontalAlignment.Left, WadSprite.VerticalAlignment.Top)),
            (WadToolCommandIds.LightingToVertexColors, _ => { }, new ObjectIdsArguments(s_everything)),
            (WadToolCommandIds.LightingToNormals, _ => { }, new ObjectIdsArguments(s_everything)),
            (WadToolCommandIds.UvToUvMapped, _ => { }, new ObjectIdsArguments(s_everything)),
            (WadToolCommandIds.UvToTiled, host => RunUnrecorded(host, WadToolCommandIds.UvToUvMapped, new ObjectIdsArguments(s_everything)), new ObjectIdsArguments(s_everything)),
            (WadToolCommandIds.TexturesConsolidate, _ => { }, new ObjectIdsArguments(s_everything)),
            (WadToolCommandIds.ObjectRemove, _ => { }, new RemoveObjectsArguments([new(WadObjectIdArgument.Moveable, 37), new(WadObjectIdArgument.Static, 5)])),
            (WadToolCommandIds.ObjectAssignId, _ => { }, new AssignIdArguments(new(WadObjectIdArgument.Static, 6), new(WadObjectIdArgument.Static, 60)))
        };

        StaUiThread.Run(() =>
        {
            using var catalogHost = new WadToolTestHost();

            string[] changing = [.. catalogHost.Host.Catalog.Descriptors.Where(descriptor => descriptor.Kind is CommandKind.Action).Select(descriptor => descriptor.Id)];
            string[] unclassified = [.. changing.Where(id => !cases.Any(entry => entry.Id == id) && !s_notRecorded.ContainsKey(id))];

            Assert.AreEqual(string.Empty, string.Join(", ", unclassified), "An Action that changes the wad needs a case here, or a reason in the list of those that are not recorded.");
        });

        try
        {
            foreach (var (id, arrange, arguments) in cases)
                CheckUndoAndRedo(id, arrange, arguments);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // Runs one case: one step, undone exactly, redone exactly, twice.
    private static void CheckUndoAndRedo(string id, Action<WadToolTestHost> arrange, object arguments)
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            host.Wads.MarkSaved();
            arrange(host);
            host.Wads.MarkSaved();

            string before = WadTextDump.Dump(host.Wads.Destination);
            int steps = host.History.UndoDescriptions.Count;

            AssertPreviewLeavesNothing(host, id, arguments, before);

            var run = RunWith(host, id, arguments);

            Assert.AreEqual(CommandRunOutcome.Completed, run.Outcome, id + ": " + run.Message);

            string after = WadTextDump.Dump(host.Wads.Destination);

            Assert.AreNotEqual(before, after, id + " changed nothing, so the case proves nothing.");
            Assert.AreEqual(steps + 1, host.History.UndoDescriptions.Count, id + " is one step.");
            Assert.IsTrue(host.Wads.HasUnsavedChanges);

            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, "edit.undo").Outcome, id);
            Assert.AreEqual(before, WadTextDump.Dump(host.Wads.Destination), id + " is undone exactly.");
            Assert.IsFalse(host.Wads.HasUnsavedChanges, "Back at the saved point the wad has no unsaved changes.");

            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, "edit.redo").Outcome, id);
            Assert.AreEqual(after, WadTextDump.Dump(host.Wads.Destination), id + " is redone exactly.");
            Assert.IsTrue(host.Wads.HasUnsavedChanges);

            Run(host, "edit.undo");
            Run(host, "edit.redo");

            Assert.AreEqual(after, WadTextDump.Dump(host.Wads.Destination), id + " survives a second round.");
        });
    }

    // A preview, as an agent asks for one, runs the command and takes it back whole.
    private static void AssertPreviewLeavesNothing(WadToolTestHost host, string id, object arguments, string before)
    {
        int steps = host.History.UndoDescriptions.Count;

        CommandBatchResult preview = host.Host.CreateRunner(static _ => null, static _ => null)
            .RunBatchAsync(new CommandBatchRequest([CommandRunRequest.Create(id, arguments)]) { Preview = true })
            .GetAwaiter()
            .GetResult();

        Assert.AreEqual(CommandRunOutcome.Completed, preview.Outcome, id + ": " + preview.Message);
        Assert.AreEqual(before, WadTextDump.Dump(host.Wads.Destination), id + " left a change behind in a preview.");
        Assert.AreEqual(steps, host.History.UndoDescriptions.Count, id + " left a step behind in a preview.");
        Assert.IsFalse(host.Wads.HasUnsavedChanges, id + " left the wad changed in a preview.");
    }

    [TestMethod]
    public void TheStepIsNamedByTheCommand_AndTheMenuShowsTheNextStep()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]));

            Assert.AreEqual("Remove objects", host.History.NextUndoDescription, "The title of the command names the step.");

            Assert.IsTrue(host.Host.Catalog.TryGetDescriptor("edit.undo", out CommandDescriptor? undo));
            Assert.AreEqual("Undo Remove objects", undo.GetContextTitle(), "The title of the menu names the step that the undo takes back.");
        });
    }

    [TestMethod]
    public void TheObjectsComeBackAsTheSameInstances()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();

            var moveable = host.Wads.Destination.Moveables[new WadMoveableId(35)];

            Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Moveable, 35)]));
            Assert.IsFalse(host.Wads.Destination.Moveables.ContainsKey(new WadMoveableId(35)));

            Run(host, "edit.undo");
            Assert.AreSame(moveable, host.Wads.Destination.Moveables[new WadMoveableId(35)], "The undo puts back the object that was there, not a copy that loses bone links.");

            Run(host, "edit.redo");
            Assert.IsFalse(host.Wads.Destination.Moveables.ContainsKey(new WadMoveableId(35)));
        });
    }

    [TestMethod]
    public void TheInteractiveCommandsThatChangeTheWadAreOneStepEach_AndUndoToo()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            host.Wads.Source = WadFixture.CreateSource();
            host.Wads.MarkSaved();

            string before = WadTextDump.Dump(host.Wads.Destination);

            // Copy from the source wad: no slot is taken, so nothing is asked.
            host.SelectInTree(WadArea.Source, [new WadMoveableId(41), new WadStaticId(7)]);
            Run(host, WadToolCommandIds.ObjectCopyFromSource);

            Assert.IsTrue(host.Wads.Destination.Moveables.ContainsKey(new WadMoveableId(41)));

            string copied = WadTextDump.Dump(host.Wads.Destination);

            Assert.AreEqual("Copy selected source objects", host.History.NextUndoDescription);

            // Delete the objects that are selected in the destination tree, after the confirmation.
            host.SelectInTree(WadArea.Destination, [new WadMoveableId(41)]);
            Run(host, WadToolCommandIds.ObjectDelete);

            Assert.IsFalse(host.Wads.Destination.Moveables.ContainsKey(new WadMoveableId(41)));
            Assert.AreEqual("Delete selected objects", host.History.NextUndoDescription);

            Run(host, "edit.undo");
            Assert.AreEqual(copied, WadTextDump.Dump(host.Wads.Destination));

            Run(host, "edit.undo");
            Assert.AreEqual(before, WadTextDump.Dump(host.Wads.Destination));
            Assert.IsFalse(host.Wads.HasUnsavedChanges);

            Run(host, "edit.redo");
            Assert.AreEqual(copied, WadTextDump.Dump(host.Wads.Destination));
        });
    }

    [TestMethod]
    public void ARunThatChangesNothingIsNoStep_AndAFailedRunIsNone()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();

            Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([]));
            Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Moveable, 999)]));
            Run(host, WadToolCommandIds.LightingToNormals, new ObjectIdsArguments([new(WadObjectIdArgument.Static, 6)]));

            Assert.IsFalse(host.History.CanUndo, "An empty list, an unknown id and a conversion that finds the type already set change nothing.");

            // Two runs of the same command are two steps: nothing merges, because no command of the window repeats an edit that belongs together.
            Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]));
            Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 6)]));

            Assert.AreEqual(2, host.History.UndoDescriptions.Count);
        });
    }

    [TestMethod]
    public void TheOldestStepsAreDroppedWhenTheHistoryOutgrowsItsBudget()
    {
        StaUiThread.Run(() =>
        {
            var wad = WadFixture.Create();
            long a = WadObjectSize.Estimate(wad.Moveables[new WadMoveableId(35)]);
            long b = WadObjectSize.Estimate(wad.Moveables[new WadMoveableId(37)]);
            long c = WadObjectSize.Estimate(wad.Moveables[new WadMoveableId(39)]);

            Assert.IsTrue(a > 1000 && b > 1000 && c > 500, "The estimate counts the data of the objects.");

            // The budget cannot hold the three removed objects: the oldest step goes, and the newest two stay.
            using var host = new WadToolTestHost(history: new WadHistoryOptions(MaxDepth: 100, MaxEstimatedBytes: a + b + c - 1));

            host.Wads.Destination = wad;

            foreach (uint id in new uint[] { 35, 37, 39 })
                Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Moveable, id)]));

            Assert.AreEqual(2, host.History.UndoDescriptions.Count, "The step of the first removal was dropped.");

            Run(host, "edit.undo");
            Run(host, "edit.undo");

            Assert.IsTrue(wad.Moveables.ContainsKey(new WadMoveableId(37)));
            Assert.IsTrue(wad.Moveables.ContainsKey(new WadMoveableId(39)));
            Assert.IsFalse(wad.Moveables.ContainsKey(new WadMoveableId(35)), "The first removal can no longer be undone.");
            Assert.IsFalse(host.History.CanUndo);
        });
    }

    [TestMethod]
    public void TheDepthIsTheOtherLimit()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost(history: new WadHistoryOptions(MaxDepth: 2));

            host.Wads.Destination = WadFixture.Create();

            foreach (uint id in new uint[] { 35, 37, 39 })
                Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Moveable, id)]));

            Assert.AreEqual(2, host.History.UndoDescriptions.Count);
        });
    }

    [TestMethod]
    public void TheHistoryEndsWhenAnotherWadBecomesTheDestination()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]));
            Run(host, "edit.undo");

            Assert.IsTrue(host.History.CanRedo);

            host.Wads.Destination = WadFixture.CreateSource();

            Assert.IsFalse(host.History.CanUndo);
            Assert.IsFalse(host.History.CanRedo, "The redo list of the old wad is gone too.");
            Assert.IsFalse(host.Host.CanRun("edit.undo"));

            host.Wads.Destination = null;

            Assert.IsNull(host.Workspace.Destination, "No wad, no history.");
            Assert.IsFalse(host.Host.CanRun("edit.undo"));
        });
    }

    [TestMethod]
    public void TheUnsavedMarkFollowsTheSavedPoint()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            host.Wads.MarkSaved();

            Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]));
            Assert.IsTrue(host.Wads.HasUnsavedChanges);

            // A save marks the point: an undo past it is unsaved again, and a redo back to it is saved.
            host.Wads.MarkSaved();
            Assert.IsFalse(host.Wads.HasUnsavedChanges);

            Run(host, "edit.undo");
            Assert.IsTrue(host.Wads.HasUnsavedChanges);

            Run(host, "edit.redo");
            Assert.IsFalse(host.Wads.HasUnsavedChanges);

            // A change that no step records (the notes in the tree) keeps the mark: the undo back to the old point does not clear it.
            host.Wads.MarkUnsaved();
            Run(host, "edit.undo");
            Run(host, "edit.redo");
            Assert.IsTrue(host.Wads.HasUnsavedChanges, "There is no saved point to undo back to.");
        });
    }

    [TestMethod]
    public void AnEditorThatCommitsIntoTheWadEndsTheHistory_AndOneThatChangesNothingDoesNot()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]));

            var history = host.WadHistory;

            history.RunUnrecorded("Edit object", static () => { });

            Assert.IsTrue(host.History.CanUndo, "The editor was cancelled: nothing changed.");

            history.RunUnrecorded("Edit object", () => host.Wads.NotifyChanged(WadArea.Destination));

            Assert.IsFalse(host.History.CanUndo, "An undo of the removal would act on a wad that the editor changed.");
            Assert.IsTrue(host.Wads.HasUnsavedChanges);
        });
    }

    [TestMethod]
    public void TheRunsOfAnAgentAreSteps_WithTheLabelOfTheAgent()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            host.Wads.MarkSaved();

            var runner = host.Host.CreateRunner();
            var request = CommandRunRequest.Create(WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Moveable, 39)]));

            using (AgentRunOrigin.BeginAgentRun())
            {
                var result = runner.RunAsync(request).GetAwaiter().GetResult();

                Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);
            }

            Assert.AreEqual("Agent: Remove objects", host.History.NextUndoDescription, "The Edit menu says that an agent did it.");
            Assert.IsFalse(AgentRunOrigin.IsAgentRun);

            Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Moveable, 37)]));

            Assert.AreEqual("Remove objects", host.History.NextUndoDescription, "A run of the user has no label.");

            Run(host, "edit.undo");
            Run(host, "edit.undo");

            Assert.IsTrue(host.Wads.Destination.Moveables.ContainsKey(new WadMoveableId(39)), "The user can take the step of the agent back.");
            Assert.IsFalse(host.Wads.HasUnsavedChanges);
        });
    }

    [TestMethod]
    public void CtrlZInATextBoxIsTheTextBoxs_AndInTheDestinationTreeItIsTheUndoOfTheWad()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]));

            var tree = new StackPanel();
            var inTree = new Button();
            var textBox = new TextBox();

            tree.Children.Add(inTree);
            tree.Children.Add(textBox);

            IInputElement? focused = textBox;
            var keys = WadToolKeyBindingTests.CreateKeys(host, new WadTreeFocus(() => focused, () => tree));
            var ctrlZ = new KeyStroke(KeyCode.Z, KeyModifiers.Control);
            var ctrlY = new KeyStroke(KeyCode.Y, KeyModifiers.Control);

            Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(ctrlZ), "The text box keeps Ctrl+Z for its text.");
            Assert.IsFalse(host.Wads.Destination.Statics.ContainsKey(new WadStaticId(5)));

            focused = new Button();

            Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(ctrlZ), "Nor does the rest of the window take it: the 3D view and the source tree have no wad undo.");

            focused = inTree;

            Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(ctrlZ));
            Assert.IsTrue(host.Wads.Destination.Statics.ContainsKey(new WadStaticId(5)));
            Assert.AreEqual(KeyStrokeDispatchOutcome.Dispatched, keys.Dispatch(ctrlY));
            Assert.IsFalse(host.Wads.Destination.Statics.ContainsKey(new WadStaticId(5)));
            Assert.AreEqual(KeyStrokeDispatchOutcome.NotHandled, keys.Dispatch(ctrlY), "Nothing is left to redo, so the key goes on to the control.");
        });
    }

    [TestMethod]
    public void UndoAndRedoAreAvailableOnlyWhenTheHistoryHasAStep_AndTheViewsAreTold()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var commands = host.Provider.GetRequiredService<WadToolCommandBindings>();
            int notices = 0;

            commands["edit.undo"].CanExecuteChanged += (_, _) => notices++;
            host.Wads.Destination = WadFixture.Create();

            Assert.IsFalse(commands["edit.undo"].CanExecute(null));
            Assert.IsFalse(commands["edit.redo"].CanExecute(null));

            Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]));

            Assert.IsTrue(commands["edit.undo"].CanExecute(null));
            Assert.IsTrue(notices > 0, "The menu reads the availability again.");

            Run(host, "edit.undo");

            Assert.IsFalse(commands["edit.undo"].CanExecute(null));
            Assert.IsTrue(commands["edit.redo"].CanExecute(null));
        });
    }

    private static void RunUnrecorded(WadToolTestHost host, string id, object arguments)
    {
        var result = RunWith(host, id, arguments);

        Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, id + ": " + result.Message);
    }

    private static CommandRunResult Run(WadToolTestHost host, string id)
        => WadToolCommandTests.Run(host, id);

    private static CommandRunResult Run<TArguments>(WadToolTestHost host, string id, TArguments arguments)
        => WadToolCommandTests.Run(host, id, arguments);

    // Runs a command with arguments of a type that the case only knows as an object, through the same request that Run builds.
    private static CommandRunResult RunWith(WadToolTestHost host, string id, object arguments)
        => arguments switch
        {
            ObjectIdsArguments ids => Run(host, id, ids),
            RemoveObjectsArguments remove => Run(host, id, remove),
            AssignIdArguments assign => Run(host, id, assign),
            CreateObjectArguments create => Run(host, id, create),
            CopyObjectsArguments copy => Run(host, id, copy),
            SetLuaPropertiesArguments lua => Run(host, id, lua),
            ImportStaticArguments importStatic => Run(host, id, importStatic),
            SetStaticPropertiesArguments staticProperties => Run(host, id, staticProperties),
            ImportMeshArguments importMesh => Run(host, id, importMesh),
            ExportMeshArguments exportMesh => Run(host, id, exportMesh),
            ReplaceTextureArguments texture => Run(host, id, texture),
            AddAnimationArguments addAnimation => Run(host, id, addAnimation),
            DeleteAnimationArguments deleteAnimation => Run(host, id, deleteAnimation),
            SetAnimationPropertiesArguments animationProperties => Run(host, id, animationProperties),
            ImportAnimationArguments importAnimation => Run(host, id, importAnimation),
            SetStateChangesArguments stateChanges => Run(host, id, stateChanges),
            SetAnimCommandsArguments animCommands => Run(host, id, animCommands),
            SetKeyFramesArguments setKeyFrames => Run(host, id, setKeyFrames),
            InsertKeyFramesArguments insertKeyFrames => Run(host, id, insertKeyFrames),
            DeleteKeyFramesArguments deleteKeyFrames => Run(host, id, deleteKeyFrames),
            InterpolateKeyFramesArguments interpolateKeyFrames => Run(host, id, interpolateKeyFrames),
            ResampleAnimationArguments resample => Run(host, id, resample),
            KeyFrameRangeArguments range => Run(host, id, range),
            SplitAnimationArguments split => Run(host, id, split),
            FixAnimationsArguments fix => Run(host, id, fix),
            SetBoundingBoxesArguments boundingBoxes => Run(host, id, boundingBoxes),
            ImportAnimationBatchArguments importBatch => Run(host, id, importBatch),
            SetBonesArguments setBones => Run(host, id, setBones),
            ResizeModelArguments setBones => Run(host, id, setBones),
            AddBoneArguments addBone => Run(host, id, addBone),
            RemoveBoneArguments removeBone => Run(host, id, removeBone),
            MoveBoneArguments moveBone => Run(host, id, moveBone),
            SetStaticLightsArguments staticLights => Run(host, id, staticLights),
            SetFacesArguments faces => Run(host, id, faces),
            SetVerticesArguments vertices => Run(host, id, vertices),
            SetMeshPropertiesArguments meshProperties => Run(host, id, meshProperties),
            AddAnimatedSetArguments addAnimatedSet => Run(host, id, addAnimatedSet),
            EditAnimatedSetArguments editAnimatedSet => Run(host, id, editAnimatedSet),
            RemoveAnimatedSetsArguments removeAnimatedSets => Run(host, id, removeAnimatedSets),
            AddSpritesArguments addSprites => Run(host, id, addSprites),
            ReplaceSpriteArguments replaceSprite => Run(host, id, replaceSprite),
            RemoveSpritesArguments removeSprites => Run(host, id, removeSprites),
            AlignSpritesArguments alignSprites => Run(host, id, alignSprites),
            _ => throw new AssertFailedException("The case has arguments of a type that the test does not know.")
        };

    // The Lua properties come from the property catalogs of the newer engine, which define the damage of the fan (moveable 470).
    private static void AddFan(WadToolTestHost host)
    {
        var wad = host.Wads.Destination;

        wad.GameVersion = TRVersion.Game.TombEngine;
        wad.Moveables.Add(new WadMoveableId(470), WadFixture.BareMoveable(470, WadFixture.CheckerTexture(8, 8)));
    }

    private static void ExportMesh(WadToolTestHost host, string path)
        => RunUnrecorded(host, WadToolCommandIds.MeshExport, new ExportMeshArguments(new(WadObjectIdArgument.Static, 5), path, Overwrite: true));

    private static void ExportAnimation(WadToolTestHost host, string path)
    {
        var moveable = host.Wads.Destination.Moveables[new WadMoveableId(35)];

        Assert.IsTrue(WadAnimationFiles.WriteXml(moveable.Animations[2], path));
    }

    private static void WriteImage(string path)
    {
        var image = ImageC.CreateNew(256, 256);

        image.Fill(new ColorC(40, 80, 120, 255));
        image.SaveToFile(path);
    }
}
