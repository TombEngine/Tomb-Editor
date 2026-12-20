using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;
using WadTool.Commands;
using WadTool.Tests.Characterization;

namespace WadTool.Tests;

/// <summary>
/// The rule that a command of the kind Action or Query never opens a dialog or a message box: an agent that runs it must not wait for the user. A failure is the failed
/// run, which the window shows to the user when the user started the run.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolActionTests
{
    private static readonly WadObjectIdArgument[] s_someObjects = [new(WadObjectIdArgument.Moveable, 35), new(WadObjectIdArgument.Static, 5)];

    [TestMethod]
    public void EveryActionAndQueryRunsWithoutAnyDialogOrMessage_WithAndWithoutAWad()
    {
        StaUiThread.Run(() =>
        {
            string[] ids;

            using (var catalog = new WadToolTestHost())
            {
                ids = [.. catalog.Host.Catalog.Descriptors.Where(descriptor => descriptor.Kind is not CommandKind.Interactive).Select(descriptor => descriptor.Id)];
            }

            Assert.IsTrue(ids.Length >= 11, "The Actions and the Queries were found.");

            foreach (bool withWad in new[] { false, true })
            {
                foreach (string id in ids)
                {
                    using var host = new WadToolTestHost();
                    int toasts = 0;

                    if (withWad)
                    {
                        host.Tool.DestinationWad = WadFixture.Create();
                        host.Tool.SetSelectedObjects(WadArea.Destination, [new WadMoveableId(35)]);
                    }

                    host.Tool.EditorEventRaised += editorEvent => toasts += editorEvent is WadToolClass.MessageEvent ? 1 : 0;
                    host.Dialogs.Strict = true;
                    host.Messages.Strict = true;

                    var result = Run(host, id);

                    Assert.AreNotEqual(CommandRunOutcome.NotFound, result.Outcome, id);

                    // With a wad, the Queries and the Actions that need nothing but the wad complete; the ones with required ids are refused without them.
                    if (withWad && id is WadToolCommandIds.WadInfo or WadToolCommandIds.ObjectsList or WadToolCommandIds.FileClearRecent)
                        Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, id + ": " + result.Message);

                    if (withWad && id is WadToolCommandIds.LightingToNormals or WadToolCommandIds.UvToTiled or WadToolCommandIds.ObjectRemove)
                        Assert.AreEqual(CommandRunOutcome.InvalidArguments, result.Outcome, id + " needs its ids.");
                    Assert.AreEqual(0, host.Dialogs.Calls, id + " asked for a dialog.");
                    Assert.AreEqual(0, host.Messages.Calls, id + " showed a message box.");
                    Assert.AreEqual(0, toasts, id + " showed a message in the window.");
                }
            }
        });
    }

    [TestMethod]
    public void TheCommandsWithIdsChangeTheDestinationWad_WithoutAnyDialog()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var tool = host.Tool;

            tool.DestinationWad = WadFixture.Create();
            tool.ToggleUnsavedChanges(false);
            host.Dialogs.Strict = true;
            host.Messages.Strict = true;

            var arguments = new ObjectIdsArguments(s_someObjects);
            var lighting = Run(host, WadToolCommandIds.LightingToNormals, arguments);

            Assert.AreEqual(CommandRunOutcome.Completed, lighting.Outcome, lighting.Message);
            Assert.IsTrue(lighting.ReadValue<ConversionResult>()?.Changed > 0, "The meshes had another lighting type.");
            Assert.IsTrue(tool.HasUnsavedChanges, "The wad is reported as changed.");
            Assert.AreEqual(0, Run(host, WadToolCommandIds.LightingToNormals, arguments).ReadValue<ConversionResult>()?.Changed, "Nothing is left to change.");

            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.UvToUvMapped, arguments).Outcome);
            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.UvToTiled, arguments).Outcome);
            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.TexturesConsolidate, arguments).Outcome);

            var assigned = Run(host, WadToolCommandIds.ObjectAssignId, new AssignIdArguments(new(WadObjectIdArgument.Static, 6), new(WadObjectIdArgument.Static, 60)));

            Assert.AreEqual(CommandRunOutcome.Completed, assigned.Outcome, assigned.Message);
            Assert.IsTrue(tool.DestinationWad.Statics.ContainsKey(new WadStaticId(60)));
            Assert.IsFalse(tool.DestinationWad.Statics.ContainsKey(new WadStaticId(6)));

            tool.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadMoveableId(37) };

            var removed = Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Moveable, 37)]));

            Assert.AreEqual(CommandRunOutcome.Completed, removed.Outcome, removed.Message);
            Assert.AreEqual(1, removed.ReadValue<ConversionResult>()?.Changed);
            Assert.IsFalse(tool.DestinationWad.Moveables.ContainsKey(new WadMoveableId(37)));
            Assert.IsNull(tool.MainSelection);

            Assert.AreEqual(0, host.Dialogs.Calls);
            Assert.AreEqual(0, host.Messages.Calls);
        });
    }

    [TestMethod]
    public void AnActionWithoutIdsIsRefused_EvenWhenObjectsAreSelected()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var tool = host.Tool;

            tool.DestinationWad = WadFixture.Create();
            tool.ToggleUnsavedChanges(false);
            tool.SetSelectedObjects(WadArea.Destination, [new WadStaticId(5)]);

            foreach (string id in new[] { WadToolCommandIds.LightingToVertexColors, WadToolCommandIds.LightingToNormals, WadToolCommandIds.UvToTiled, WadToolCommandIds.UvToUvMapped, WadToolCommandIds.TexturesConsolidate })
            {
                Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, id).Outcome, id + " does not take what the user selected.");
                Assert.AreEqual(CommandRunOutcome.InvalidArguments, RunJson(host, id, "{\"ids\":null}").Outcome, id + " with a null list of ids.");
            }

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, RunJson(host, WadToolCommandIds.ObjectRemove, "{\"ids\":null}").Outcome);
            Assert.IsFalse(tool.HasUnsavedChanges, "Nothing was changed.");
        });
    }

    [TestMethod]
    public void AnIdThatNamesNoObjectIsRefusedBeforeAnythingChanges()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var tool = host.Tool;

            tool.DestinationWad = WadFixture.Create();
            tool.ToggleUnsavedChanges(false);
            tool.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadMoveableId(35) };

            WadObjectIdArgument[] ids = [new(WadObjectIdArgument.Moveable, 35), new(WadObjectIdArgument.Moveable, 999)];

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments(ids)).Outcome);
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.LightingToNormals, new ObjectIdsArguments(ids)).Outcome);
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.UvToTiled, new ObjectIdsArguments(ids)).Outcome);
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.TexturesConsolidate, new ObjectIdsArguments(ids)).Outcome);

            Assert.AreEqual(3, tool.DestinationWad.Moveables.Count, "The object that does exist was not removed either.");
            Assert.IsNotNull(tool.MainSelection, "The selected object stays.");
            Assert.IsFalse(tool.HasUnsavedChanges, "No change was reported.");
        });
    }

    [TestMethod]
    public void NothingToDoIsNotAChange()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var tool = host.Tool;

            tool.DestinationWad = WadFixture.Create();
            tool.ToggleUnsavedChanges(false);
            tool.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadMoveableId(35) };

            var removed = Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([]));

            Assert.AreEqual(CommandRunOutcome.Completed, removed.Outcome, removed.Message);
            Assert.AreEqual(0, removed.ReadValue<ConversionResult>()?.Changed);
            Assert.IsNotNull(tool.MainSelection, "Nothing was removed, so the selected object stays.");
            Assert.IsFalse(tool.HasUnsavedChanges);

            var sameTwice = Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5), new(WadObjectIdArgument.Static, 5)]));

            Assert.AreEqual(1, sameTwice.ReadValue<ConversionResult>()?.Changed, "The result counts the objects that were removed, and an id given twice is one object.");
        });
    }

    [TestMethod]
    public void AnObjectCannotMoveToASlotOfAnotherKind_AndStaysWhereItIs()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var tool = host.Tool;

            tool.DestinationWad = WadFixture.Create();
            tool.ToggleUnsavedChanges(false);

            var result = Run(host, WadToolCommandIds.ObjectAssignId, new AssignIdArguments(new(WadObjectIdArgument.Moveable, 35), new(WadObjectIdArgument.Static, 77)));

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, result.Outcome, result.Message);
            Assert.IsTrue(tool.DestinationWad.Moveables.ContainsKey(new WadMoveableId(35)), "The object was not removed.");
            Assert.IsFalse(tool.DestinationWad.Statics.ContainsKey(new WadStaticId(77)));
            Assert.IsFalse(tool.HasUnsavedChanges);
        });
    }

    [TestMethod]
    public void TheQueriesAnswerWithoutAWad_AndWithOne()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var none = Run(host, WadToolCommandIds.WadInfo).ReadValue<WadSummary>();

            Assert.AreEqual(false, none?.Loaded);
            Assert.AreEqual(0, Run(host, WadToolCommandIds.ObjectsList).ReadValue<WadObjectList>()?.Objects.Count);

            host.Tool.DestinationWad = WadFixture.Create();
            host.Tool.SourceWad = WadFixture.CreateSource();
            host.Tool.ToggleUnsavedChanges(true);

            var info = Run(host, WadToolCommandIds.WadInfo).ReadValue<WadSummary>();

            Assert.AreEqual(new WadSummary("destination", true, null, "TR4", true, 3, 2, 1), info);
            Assert.AreEqual(1, Run(host, WadToolCommandIds.WadInfo, new WadAreaArguments("source")).ReadValue<WadSummary>()?.Moveables);

            var list = Run(host, WadToolCommandIds.ObjectsList).ReadValue<WadObjectList>() ?? throw new AssertFailedException("objects.list answered nothing.");

            Assert.AreEqual(6, list.Objects.Count);
            CollectionAssert.AreEqual(
                new[] { WadObjectIdArgument.Moveable, WadObjectIdArgument.Moveable, WadObjectIdArgument.Moveable, WadObjectIdArgument.Static, WadObjectIdArgument.Static, WadObjectIdArgument.SpriteSequence },
                list.Objects.Select(item => item.Id.Kind).ToArray(),
                "The moveables come first, then the statics, then the sprite sequences.");
            CollectionAssert.AreEqual(new uint[] { 35, 37, 39 }, list.Objects.Where(item => item.Id.Kind == WadObjectIdArgument.Moveable).Select(item => item.Id.TypeId).ToArray());
            Assert.IsTrue(list.Objects.All(item => !string.IsNullOrWhiteSpace(item.Name)));
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.WadInfo, new WadAreaArguments("elsewhere")).Outcome);
        });
    }

    [TestMethod]
    public void AnIdThatCannotBeUsedIsRefused_AndAFailureIsTheFailedRunWithoutAnyBox()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var tool = host.Tool;

            host.Dialogs.Strict = true;
            host.Messages.Strict = true;

            Assert.AreEqual(
                CommandRunOutcome.InvalidArguments,
                Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new("sound", 1)])).Outcome,
                "The kind is none of the three.");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.ObjectRemove).Outcome, "The ids are required, so a run without arguments is refused.");
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.ObjectAssignId).Outcome);

            Assert.AreEqual(
                CommandRunOutcome.Failed,
                Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Moveable, 35)])).Outcome,
                "No destination wad is open.");

            tool.DestinationWad = WadFixture.Create();

            Assert.AreEqual(
                CommandRunOutcome.InvalidArguments,
                Run(host, WadToolCommandIds.ObjectAssignId, new AssignIdArguments(new(WadObjectIdArgument.Moveable, 35), new(WadObjectIdArgument.Moveable, 37))).Outcome,
                "The slot is occupied.");
            Assert.AreEqual(
                CommandRunOutcome.InvalidArguments,
                Run(host, WadToolCommandIds.ObjectAssignId, new AssignIdArguments(new(WadObjectIdArgument.Moveable, 999), new(WadObjectIdArgument.Moveable, 1000))).Outcome,
                "The object is not there.");
            Assert.AreEqual(3, tool.DestinationWad.Moveables.Count, "Nothing changed.");

            Assert.AreEqual(0, host.Dialogs.Calls);
            Assert.AreEqual(0, host.Messages.Calls);
        });
    }

    [TestMethod]
    public void UnloadReferenceCompletesWhenALevelIsLoaded_AndClearRecentCompletes()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var tool = host.Tool;

            tool.ReferenceLevel = Level.CreateSimpleLevel();
            tool.Configuration.Tool_ReferenceProject = @"C:\Levels\reference.prj2";
            host.Session.AddRecentFile(@"C:\Wads\a.wad2");
            host.Dialogs.Strict = true;
            host.Messages.Strict = true;

            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.ReferenceUnload).Outcome);
            Assert.IsNull(tool.ReferenceLevel);
            Assert.AreEqual(string.Empty, tool.Configuration.Tool_ReferenceProject);

            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.FileClearRecent).Outcome);
            Assert.AreEqual(0, host.Session.RecentFiles.Count);
        });
    }

    [TestMethod]
    public void TheIdsOfTheCommandsAreThoseOfTheWad()
    {
        IWadObjectId[] ids = [new WadMoveableId(7), new WadStaticId(8), new WadSpriteSequenceId(9)];

        foreach (var id in ids)
            Assert.AreEqual(id, WadObjectIdArgument.From(id).ToId());

        Assert.ThrowsException<ArgumentException>(() => new WadObjectIdArgument("light", 1).ToId());
    }

    [TestMethod]
    public void TheContentCommandsReadBackWhatTheyChanged_AndRefuseOccupiedSlotsStaleListsAndLostWork()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var tool = host.Tool;
            var folder = Directory.CreateTempSubdirectory("WadToolActionTests");

            try
            {
                tool.DestinationWad = WadFixture.Create();
                tool.SourceWad = WadFixture.CreateSource();
                host.Dialogs.Strict = true;
                host.Messages.Strict = true;

                var lara = new WadObjectIdArgument(WadObjectIdArgument.Moveable, 35);
                var details = Run(host, WadToolCommandIds.ObjectGet, new ObjectArguments(lara)).ReadValue<ObjectDetails>() ?? throw new AssertFailedException("object.get answered nothing.");

                Assert.AreEqual(4, details.Moveable?.Bones.Count);
                Assert.AreEqual(3, details.Moveable?.Animations);

                // The list of animations carries the fingerprint that the edits of an animation check.
                var list = Run(host, WadToolCommandIds.AnimationsList, new ObjectArguments(lara)).ReadValue<AnimationList>() ?? throw new AssertFailedException("animations.list answered nothing.");

                Assert.AreEqual(3, list.Animations.Count);
                Assert.AreEqual(CommandRunOutcome.Failed, Run(host, WadToolCommandIds.AnimationDelete, new DeleteAnimationArguments(lara, 1, "0000000000000000")).Outcome, "A stale list is refused.");
                Assert.AreEqual(3, tool.DestinationWad.Moveables[new WadMoveableId(35)].Animations.Count);

                var deleted = Run(host, WadToolCommandIds.AnimationDelete, new DeleteAnimationArguments(lara, 1, list.Fingerprint));
                var deletion = deleted.ReadValue<DeleteAnimationResult>() ?? throw new AssertFailedException(deleted.Message);

                Assert.AreEqual(2, deletion.Count);
                CollectionAssert.AreEqual(new[] { 0 }, deletion.Orphaned.ToArray(), "Stand went on to Walk.");
                Assert.AreNotEqual(list.Fingerprint, deletion.Fingerprint);

                var edited = Run(host, WadToolCommandIds.AnimationSetProperties, new SetAnimationPropertiesArguments(lara, 1, deletion.Fingerprint, Name: "Leap", NextAnimation: 0))
                    .ReadValue<AnimationEditResult>() ?? throw new AssertFailedException("animation.setProperties answered nothing.");

                Assert.AreEqual("Leap", edited.Animation.Name);
                Assert.AreEqual(0, edited.Animation.NextAnimation);

                // A copy into an occupied slot needs replace.
                var copy = new CopyObjectsArguments([new(new(WadObjectIdArgument.Static, WadFixture.SourceStaticId), new(WadObjectIdArgument.Static, 5))]);

                Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.ObjectCopy, copy).Outcome);

                var copied = Run(host, WadToolCommandIds.ObjectCopy, copy with { Replace = true }).ReadValue<CopyObjectsResult>() ?? throw new AssertFailedException("object.copy answered nothing.");

                Assert.AreEqual(1, copied.Copied.Count);
                Assert.AreEqual(1, copied.Replaced.Count);

                // The wad with changes is saved to the path of the run.
                string file = Path.Combine(folder.FullName, "saved.wad2");
                var saved = Run(host, WadToolCommandIds.WadSave, new SaveWadArguments(file)).ReadValue<WadFileResult>() ?? throw new AssertFailedException("wad.save answered nothing.");

                Assert.AreEqual(file, saved.Wad.File);
                Assert.IsFalse(saved.Wad.HasUnsavedChanges);
                Assert.IsFalse(tool.HasUnsavedChanges);
                Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.WadSave, new SaveWadArguments(Path.Combine(folder.FullName, "other.wad"))).Outcome, "WadTool saves .wad2 files.");

                // A wad with changes is not replaced by an open unless the changes may be dropped.
                Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.AnimationSetProperties, new SetAnimationPropertiesArguments(lara, 1, Name: "Jump")).Outcome);
                Assert.IsTrue(tool.HasUnsavedChanges);
                Assert.AreEqual(CommandRunOutcome.Failed, Run(host, WadToolCommandIds.WadOpen, new OpenWadFileArguments(file)).Outcome);

                var opened = Run(host, WadToolCommandIds.WadOpen, new OpenWadFileArguments(file, DiscardUnsavedChanges: true)).ReadValue<WadFileResult>() ?? throw new AssertFailedException("wad.open answered nothing.");

                Assert.AreEqual(3, opened.Wad.Moveables);
                Assert.AreEqual(2, tool.DestinationWad.Moveables[new WadMoveableId(35)].Animations.Count, "The open read the saved wad.");
                Assert.AreEqual("Leap", tool.DestinationWad.Moveables[new WadMoveableId(35)].Animations[1].Name, "The open dropped the edit after the save.");

                // A new static gets a mesh of its own, not the shared empty mesh.
                Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.ObjectCreate, new CreateObjectArguments(new(WadObjectIdArgument.Static, 40))).Outcome);
                Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.ObjectCreate, new CreateObjectArguments(new(WadObjectIdArgument.Static, 41))).Outcome);

                var firstMesh = tool.DestinationWad.Statics[new WadStaticId(40)].Mesh;
                var secondMesh = tool.DestinationWad.Statics[new WadStaticId(41)].Mesh;

                Assert.AreNotSame(firstMesh, secondMesh);
                Assert.AreNotSame(WadMesh.Empty, firstMesh);

                Assert.AreEqual(0, host.Dialogs.Calls);
                Assert.AreEqual(0, host.Messages.Calls);
            }
            finally
            {
                folder.Delete(true);
            }
        });
    }

    private static CommandRunResult RunJson(WadToolTestHost host, string id, string json)
        => host.Host.RunAsync(new CommandRunRequest(id, JsonDocument.Parse(json).RootElement)).GetAwaiter().GetResult();

    private static CommandRunResult Run(WadToolTestHost host, string id)
        => WadToolCommandTests.Run(host, id);

    private static CommandRunResult Run<TArguments>(WadToolTestHost host, string id, TArguments arguments)
        => WadToolCommandTests.Run(host, id, arguments);
}
