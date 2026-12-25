using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;
using WadTool.Commands;
using WadTool.Operations;
using WadTool.Services;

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
                        host.Wads.Destination = WadFixture.Create();
                        host.SelectInTree(WadArea.Destination, [new WadMoveableId(35)]);
                    }

                    host.Notifications.Posted += _ => toasts++;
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

            host.Wads.Destination = WadFixture.Create();
            host.Wads.MarkSaved();
            host.Dialogs.Strict = true;
            host.Messages.Strict = true;

            var arguments = new ObjectIdsArguments(s_someObjects);
            var lighting = Run(host, WadToolCommandIds.LightingToNormals, arguments);

            Assert.AreEqual(CommandRunOutcome.Completed, lighting.Outcome, lighting.Message);
            Assert.IsTrue(lighting.ReadValue<ConversionResult>()?.Changed > 0, "The meshes had another lighting type.");
            Assert.IsTrue(host.Wads.HasUnsavedChanges, "The wad is reported as changed.");
            Assert.AreEqual(0, Run(host, WadToolCommandIds.LightingToNormals, arguments).ReadValue<ConversionResult>()?.Changed, "Nothing is left to change.");

            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.UvToUvMapped, arguments).Outcome);
            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.UvToTiled, arguments).Outcome);
            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.TexturesConsolidate, arguments).Outcome);

            var assigned = Run(host, WadToolCommandIds.ObjectAssignId, new AssignIdArguments(new(WadObjectIdArgument.Static, 6), new(WadObjectIdArgument.Static, 60)));

            Assert.AreEqual(CommandRunOutcome.Completed, assigned.Outcome, assigned.Message);
            Assert.IsTrue(host.Wads.Destination.Statics.ContainsKey(new WadStaticId(60)));
            Assert.IsFalse(host.Wads.Destination.Statics.ContainsKey(new WadStaticId(6)));

            host.Workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadMoveableId(37) };

            var removed = Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Moveable, 37)]));

            Assert.AreEqual(CommandRunOutcome.Completed, removed.Outcome, removed.Message);
            Assert.AreEqual(1, removed.ReadValue<ConversionResult>()?.Changed);
            Assert.IsFalse(host.Wads.Destination.Moveables.ContainsKey(new WadMoveableId(37)));
            Assert.IsNull(host.Workspace.MainSelection);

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

            host.Wads.Destination = WadFixture.Create();
            host.Wads.MarkSaved();
            host.SelectInTree(WadArea.Destination, [new WadStaticId(5)]);

            foreach (string id in new[] { WadToolCommandIds.LightingToVertexColors, WadToolCommandIds.LightingToNormals, WadToolCommandIds.UvToTiled, WadToolCommandIds.UvToUvMapped, WadToolCommandIds.TexturesConsolidate })
            {
                Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, id).Outcome, id + " does not take what the user selected.");
                Assert.AreEqual(CommandRunOutcome.InvalidArguments, WadToolCommandTests.RunJson(host, id, "{\"ids\":null}").Outcome, id + " with a null list of ids.");
            }

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, WadToolCommandTests.RunJson(host, WadToolCommandIds.ObjectRemove, "{\"ids\":null}").Outcome);
            Assert.IsFalse(host.Wads.HasUnsavedChanges, "Nothing was changed.");
        });
    }

    [TestMethod]
    public void AnIdThatNamesNoObjectIsRefusedBeforeAnythingChanges()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            host.Wads.MarkSaved();
            host.Workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadMoveableId(35) };

            WadObjectIdArgument[] ids = [new(WadObjectIdArgument.Moveable, 35), new(WadObjectIdArgument.Moveable, 999)];

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments(ids)).Outcome);
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.LightingToNormals, new ObjectIdsArguments(ids)).Outcome);
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.UvToTiled, new ObjectIdsArguments(ids)).Outcome);
            Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.TexturesConsolidate, new ObjectIdsArguments(ids)).Outcome);

            Assert.AreEqual(3, host.Wads.Destination.Moveables.Count, "The object that does exist was not removed either.");
            Assert.IsNotNull(host.Workspace.MainSelection, "The selected object stays.");
            Assert.IsFalse(host.Wads.HasUnsavedChanges, "No change was reported.");
        });
    }

    [TestMethod]
    public void NothingToDoIsNotAChange()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Wads.Destination = WadFixture.Create();
            host.Wads.MarkSaved();
            host.Workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadMoveableId(35) };

            var removed = Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([]));

            Assert.AreEqual(CommandRunOutcome.Completed, removed.Outcome, removed.Message);
            Assert.AreEqual(0, removed.ReadValue<ConversionResult>()?.Changed);
            Assert.IsNotNull(host.Workspace.MainSelection, "Nothing was removed, so the selected object stays.");
            Assert.IsFalse(host.Wads.HasUnsavedChanges);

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

            host.Wads.Destination = WadFixture.Create();
            host.Wads.MarkSaved();

            var result = Run(host, WadToolCommandIds.ObjectAssignId, new AssignIdArguments(new(WadObjectIdArgument.Moveable, 35), new(WadObjectIdArgument.Static, 77)));

            Assert.AreEqual(CommandRunOutcome.InvalidArguments, result.Outcome, result.Message);
            Assert.IsTrue(host.Wads.Destination.Moveables.ContainsKey(new WadMoveableId(35)), "The object was not removed.");
            Assert.IsFalse(host.Wads.Destination.Statics.ContainsKey(new WadStaticId(77)));
            Assert.IsFalse(host.Wads.HasUnsavedChanges);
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

            host.Wads.Destination = WadFixture.Create();
            host.Wads.Source = WadFixture.CreateSource();
            host.Wads.MarkUnsaved();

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
            Assert.AreEqual((6, 0, 0), (list.Total, list.Offset, list.Remaining));

            // A static without a catalog name is found by the name of its mesh.
            host.Wads.Destination.Statics[new WadStaticId(6)].Mesh.Name = "Red_Car";

            WadObjectList cars = Run(host, WadToolCommandIds.ObjectsList, new ListObjectsArguments(Name: "car")).ReadValue<WadObjectList>()!;
            WadObjectList page = Run(host, WadToolCommandIds.ObjectsList, new ListObjectsArguments(Offset: 3, Limit: 2)).ReadValue<WadObjectList>()!;

            Assert.AreEqual((6u, "Red_Car", 1), (cars.Objects.Single().Id.TypeId, cars.Objects.Single().Mesh, cars.Total));
            CollectionAssert.AreEqual(new uint[] { 5, 6 }, page.Objects.Select(static item => item.Id.TypeId).ToArray());
            Assert.AreEqual((6, 3, 1), (page.Total, page.Offset, page.Remaining));
        });
    }

    [TestMethod]
    public void AnIdThatCannotBeUsedIsRefused_AndAFailureIsTheFailedRunWithoutAnyBox()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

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

            host.Wads.Destination = WadFixture.Create();

            Assert.AreEqual(
                CommandRunOutcome.InvalidArguments,
                Run(host, WadToolCommandIds.ObjectAssignId, new AssignIdArguments(new(WadObjectIdArgument.Moveable, 35), new(WadObjectIdArgument.Moveable, 37))).Outcome,
                "The slot is occupied.");
            Assert.AreEqual(
                CommandRunOutcome.InvalidArguments,
                Run(host, WadToolCommandIds.ObjectAssignId, new AssignIdArguments(new(WadObjectIdArgument.Moveable, 999), new(WadObjectIdArgument.Moveable, 1000))).Outcome,
                "The object is not there.");
            Assert.AreEqual(3, host.Wads.Destination.Moveables.Count, "Nothing changed.");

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

            host.Provider.GetRequiredService<ReferenceLevelService>().Replace(Level.CreateSimpleLevel());
            host.Session.Configuration.Tool_ReferenceProject = @"C:\Levels\reference.prj2";
            host.Session.AddRecentFile(@"C:\Wads\a.wad2");
            host.Dialogs.Strict = true;
            host.Messages.Strict = true;

            Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.ReferenceUnload).Outcome);
            Assert.IsNull(host.Provider.GetRequiredService<IReferenceLevelService>().Level);
            Assert.AreEqual(string.Empty, host.Session.Configuration.Tool_ReferenceProject);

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
            var folder = Directory.CreateTempSubdirectory("WadToolActionTests");

            try
            {
                host.Wads.Destination = WadFixture.Create();
                host.Wads.Source = WadFixture.CreateSource();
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
                Assert.AreEqual(3, host.Wads.Destination.Moveables[new WadMoveableId(35)].Animations.Count);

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
                Assert.IsFalse(host.Wads.HasUnsavedChanges);
                Assert.AreEqual(CommandRunOutcome.InvalidArguments, Run(host, WadToolCommandIds.WadSave, new SaveWadArguments(Path.Combine(folder.FullName, "other.wad"))).Outcome, "WadTool saves .wad2 files.");

                // A file that something else wrote since is replaced only when the agent says so.
                File.SetLastWriteTimeUtc(file, File.GetLastWriteTimeUtc(file).AddHours(1.0));

                var refused = Run(host, WadToolCommandIds.WadSave, new SaveWadArguments());

                Assert.AreEqual(CommandRunOutcome.Failed, refused.Outcome);
                StringAssert.Contains(refused.Message, "replaceChangedFile");
                Assert.AreEqual(CommandRunOutcome.Failed, Run(host, WadToolCommandIds.WadSave, new SaveWadArguments(file, Overwrite: true)).Outcome);
                Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.WadSave, new SaveWadArguments(ReplaceChangedFile: true)).Outcome);
                Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.WadSave, new SaveWadArguments()).Outcome, "The file is the one that was just saved.");

                // A wad with changes is not replaced by an open unless the changes may be dropped.
                Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.AnimationSetProperties, new SetAnimationPropertiesArguments(lara, 1, Name: "Jump")).Outcome);
                Assert.IsTrue(host.Wads.HasUnsavedChanges);
                Assert.AreEqual(CommandRunOutcome.Failed, Run(host, WadToolCommandIds.WadOpen, new OpenWadFileArguments(file)).Outcome);

                var opened = Run(host, WadToolCommandIds.WadOpen, new OpenWadFileArguments(file, DiscardUnsavedChanges: true)).ReadValue<WadFileResult>() ?? throw new AssertFailedException("wad.open answered nothing.");

                Assert.AreEqual(3, opened.Wad.Moveables);
                Assert.AreEqual(2, host.Wads.Destination.Moveables[new WadMoveableId(35)].Animations.Count, "The open read the saved wad.");
                Assert.AreEqual("Leap", host.Wads.Destination.Moveables[new WadMoveableId(35)].Animations[1].Name, "The open dropped the edit after the save.");

                // A new static gets a mesh of its own, not the shared empty mesh.
                Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.ObjectCreate, new CreateObjectArguments(new(WadObjectIdArgument.Static, 40))).Outcome);
                Assert.AreEqual(CommandRunOutcome.Completed, Run(host, WadToolCommandIds.ObjectCreate, new CreateObjectArguments(new(WadObjectIdArgument.Static, 41))).Outcome);

                var firstMesh = host.Wads.Destination.Statics[new WadStaticId(40)].Mesh;
                var secondMesh = host.Wads.Destination.Statics[new WadStaticId(41)].Mesh;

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

    [TestMethod]
    public void AnAnimationImportReadsBackWhatItChanged_AndAnotherSkeletonOrAStaleListIsRefusedWithoutAStep()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var folder = Directory.CreateTempSubdirectory("WadToolActionTests");

            try
            {
                host.Wads.Destination = WadFixture.Create();
                host.Dialogs.Strict = true;
                host.Messages.Strict = true;

                // Walk of the four bones of Lara, as the animation editor exports it.
                string file = Path.Combine(folder.FullName, "walk.anim");
                var lara = new WadObjectIdArgument(WadObjectIdArgument.Moveable, 35);
                var laraMoveable = host.Wads.Destination.Moveables[new WadMoveableId(35)];

                Assert.IsTrue(WadAnimationFiles.WriteXml(laraMoveable.Animations[1], file));

                var contents = Run(host, WadToolCommandIds.AnimationFileList, new ListAnimationFileArguments(file)).ReadValue<AnimationFileList>()
                    ?? throw new AssertFailedException("animationFile.list answered nothing.");

                Assert.AreEqual("xml", contents.Format);
                Assert.IsTrue(contents.HasProperties);
                Assert.AreEqual("Walk", contents.Animations.Single().Name);
                Assert.AreEqual(4, contents.Animations.Single().Bones);

                // The moveable of two bones refuses it, and nothing changes.
                int steps = host.History.UndoDescriptions.Count;
                var refused = Run(host, WadToolCommandIds.AnimationImport, new ImportAnimationArguments(new(WadObjectIdArgument.Moveable, 37), file));

                Assert.AreEqual(CommandRunOutcome.InvalidArguments, refused.Outcome);
                StringAssert.Contains(refused.Message, "rotates 4 bones");
                Assert.AreEqual(1, host.Wads.Destination.Moveables[new WadMoveableId(37)].Animations.Count);
                Assert.AreEqual(steps, host.History.UndoDescriptions.Count);

                // As a new animation, with its parameters from the file.
                var list = Run(host, WadToolCommandIds.AnimationsList, new ObjectArguments(lara)).ReadValue<AnimationList>() ?? throw new AssertFailedException("animations.list answered nothing.");
                var added = Run(host, WadToolCommandIds.AnimationImport, new ImportAnimationArguments(lara, file, Name: "Walk again", Fingerprint: list.Fingerprint)).ReadValue<ImportAnimationResult>()
                    ?? throw new AssertFailedException("animation.import answered nothing.");

                Assert.IsFalse(added.Replaced);
                Assert.IsTrue(added.PropertiesFromFile);
                Assert.AreEqual(3, added.Animation.Index);
                Assert.AreEqual(4, added.Count);
                Assert.AreEqual("Walk again", added.Animation.Name);
                Assert.AreEqual(6, added.Animation.KeyFrames);
                Assert.AreEqual(2, added.Animation.NextAnimation);
                Assert.AreEqual(0, added.Warnings.Count, string.Join(" ", added.Warnings));

                // The old list is stale now; the answer gives the new fingerprint.
                Assert.AreEqual(CommandRunOutcome.Failed, Run(host, WadToolCommandIds.AnimationImport, new ImportAnimationArguments(lara, file, Replace: 0, Fingerprint: list.Fingerprint)).Outcome);

                var replaced = Run(host, WadToolCommandIds.AnimationImport, new ImportAnimationArguments(lara, file, Replace: 0, Fingerprint: added.Fingerprint)).ReadValue<ImportAnimationResult>()
                    ?? throw new AssertFailedException("animation.import answered nothing.");

                Assert.IsTrue(replaced.Replaced);
                Assert.AreEqual(0, replaced.Animation.Index);
                Assert.AreEqual("Walk", replaced.Animation.Name, "The file names the animation that it replaces.");
                Assert.AreEqual(4, replaced.Count);
                Assert.AreEqual(steps + 2, host.History.UndoDescriptions.Count, "Each import is one step.");

                Assert.AreEqual(0, host.Dialogs.Calls);
                Assert.AreEqual(0, host.Messages.Calls);
            }
            finally
            {
                folder.Delete(true);
            }
        });
    }

    private static CommandRunResult Run(WadToolTestHost host, string id)
        => WadToolCommandTests.Run(host, id);

    private static CommandRunResult Run<TArguments>(WadToolTestHost host, string id, TArguments arguments)
        => WadToolCommandTests.Run(host, id, arguments);
}
