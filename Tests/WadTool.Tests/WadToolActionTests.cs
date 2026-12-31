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
/// The rule that a command of the kind Action never opens a dialog or a message box. A failure is the failed run, which the window shows to the user. The operations without a
/// dialog that the commands of the window run after their questions refuse what they cannot do before anything changes.
/// </summary>
[TestClass]
[DoNotParallelize]
public class WadToolActionTests
{
    private static readonly WadObjectIdArgument[] s_someObjects = [new(WadObjectIdArgument.Moveable, 35), new(WadObjectIdArgument.Static, 5)];

    [TestMethod]
    public void EveryActionRunsWithoutAnyDialogOrMessage_WithAndWithoutAWad()
    {
        StaUiThread.Run(() =>
        {
            string[] ids;

            using (var catalog = new WadToolTestHost())
            {
                ids = [.. catalog.Host.Catalog.Descriptors.Where(descriptor => descriptor.Kind is not CommandKind.Interactive).Select(descriptor => descriptor.Id)];
            }

            Assert.IsTrue(ids.Length >= 9, "The Actions were found.");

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

                    // The Action that needs nothing completes; the ones with required ids are refused without them.
                    if (withWad && id is WadToolCommandIds.FileClearRecent)
                        Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, id + ": " + result.Message);

                    if (withWad && id is WadToolCommandIds.LightingToNormals or WadToolCommandIds.UvToTiled)
                        Assert.AreEqual(CommandRunOutcome.InvalidArguments, result.Outcome, id + " needs its ids.");
                    Assert.AreEqual(0, host.Dialogs.Calls, id + " asked for a dialog.");
                    Assert.AreEqual(0, host.Messages.Calls, id + " showed a message box.");
                    Assert.AreEqual(0, toasts, id + " showed a message in the window.");
                }
            }
        });
    }

    [TestMethod]
    public void TheConversionsAndTheOperationsWithIdsChangeTheDestinationWad_WithoutAnyDialog()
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

            host.Shell.AssignId(new WadStaticId(6), new WadStaticId(60));

            Assert.IsTrue(host.Wads.Destination.Statics.ContainsKey(new WadStaticId(60)));
            Assert.IsFalse(host.Wads.Destination.Statics.ContainsKey(new WadStaticId(6)));

            host.Workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadMoveableId(37) };

            Assert.AreEqual(1, host.RemoveObjects(new WadMoveableId(37)));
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

            Assert.ThrowsException<ArgumentException>(() => host.RemoveObjects([.. ids.Select(static id => id.ToId())]));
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

            Assert.AreEqual(0, host.RemoveObjects());
            Assert.IsNotNull(host.Workspace.MainSelection, "Nothing was removed, so the selected object stays.");
            Assert.IsFalse(host.Wads.HasUnsavedChanges);

            Assert.AreEqual(1, host.RemoveObjects(new WadStaticId(5), new WadStaticId(5)), "The result counts the objects that were removed, and an id given twice is one object.");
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

            Assert.ThrowsException<ArgumentException>(() => host.Shell.AssignId(new WadMoveableId(35), new WadStaticId(77)));
            Assert.IsTrue(host.Wads.Destination.Moveables.ContainsKey(new WadMoveableId(35)), "The object was not removed.");
            Assert.IsFalse(host.Wads.Destination.Statics.ContainsKey(new WadStaticId(77)));
            Assert.IsFalse(host.Wads.HasUnsavedChanges);
        });
    }

    [TestMethod]
    public void AnIdThatCannotBeUsedIsRefusedWithoutAnyBox()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();

            host.Dialogs.Strict = true;
            host.Messages.Strict = true;

            Assert.ThrowsException<InvalidOperationException>(() => host.RemoveObjects(new WadMoveableId(35)), "No destination wad is open.");

            host.Wads.Destination = WadFixture.Create();

            Assert.AreEqual(
                CommandRunOutcome.InvalidArguments,
                Run(host, WadToolCommandIds.LightingToNormals, new ObjectIdsArguments([new("sound", 1)])).Outcome,
                "The kind is none of the three.");
            Assert.ThrowsException<ArgumentException>(() => host.Shell.AssignId(new WadMoveableId(35), new WadMoveableId(37)), "The slot is occupied.");
            Assert.ThrowsException<ArgumentException>(() => host.Shell.AssignId(new WadMoveableId(999), new WadMoveableId(1000)), "The object is not there.");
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
    public void ANewStaticGetsAMeshOfItsOwn_NotTheSharedEmptyMesh()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var content = host.Provider.GetRequiredService<WadContentService>();

            host.Wads.Destination = WadFixture.Create();
            content.CreateObject(new WadStaticId(40));
            content.CreateObject(new WadStaticId(41));

            var firstMesh = host.Wads.Destination.Statics[new WadStaticId(40)].Mesh;
            var secondMesh = host.Wads.Destination.Statics[new WadStaticId(41)].Mesh;

            Assert.AreNotSame(firstMesh, secondMesh);
            Assert.AreNotSame(WadMesh.Empty, firstMesh);
            Assert.ThrowsException<ArgumentException>(() => content.CreateObject(new WadStaticId(40)), "The slot is occupied.");
        });
    }

    private static CommandRunResult Run(WadToolTestHost host, string id)
        => WadToolCommandTests.Run(host, id);

    private static CommandRunResult Run<TArguments>(WadToolTestHost host, string id, TArguments arguments)
        => WadToolCommandTests.Run(host, id, arguments);
}
