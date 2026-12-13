using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TestSupport;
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
    public void AConversionWithoutIdsTakesTheSelectionOfTheDestinationTree()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var tool = host.Tool;

            tool.DestinationWad = WadFixture.Create();
            tool.SetSelectedObjects(WadArea.Destination, [new WadStaticId(5)]);

            var result = Run(host, WadToolCommandIds.LightingToNormals);

            Assert.AreEqual(CommandRunOutcome.Completed, result.Outcome, result.Message);
            Assert.AreEqual(1, result.ReadValue<ConversionResult>()?.Changed, "The static 5 was converted, and it is the only object that was selected.");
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
                CommandRunOutcome.Failed,
                Run(host, WadToolCommandIds.ObjectAssignId, new AssignIdArguments(new(WadObjectIdArgument.Moveable, 35), new(WadObjectIdArgument.Moveable, 37))).Outcome,
                "The slot is occupied.");
            Assert.AreEqual(
                CommandRunOutcome.Failed,
                Run(host, WadToolCommandIds.ObjectAssignId, new AssignIdArguments(new(WadObjectIdArgument.Moveable, 999), new(WadObjectIdArgument.Moveable, 1000))).Outcome,
                "The object is not there.");
            Assert.AreEqual(3, tool.DestinationWad.Moveables.Count, "Nothing changed.");

            Assert.AreEqual(0, host.Dialogs.Calls);
            Assert.AreEqual(0, host.Messages.Calls);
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

    private static CommandRunResult Run(WadToolTestHost host, string id)
        => WadToolCommandTests.Run(host, id);

    private static CommandRunResult Run<TArguments>(WadToolTestHost host, string id, TArguments arguments)
        => WadToolCommandTests.Run(host, id, arguments);
}
