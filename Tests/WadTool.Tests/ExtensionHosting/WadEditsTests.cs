using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using TestSupport;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Wad;
using WadTool.Documents;
using WadTool.Extensions;
using WadTool.Features.Dialogs.LuaProperties;
using WadTool.History;
using WadTool.Operations;
using WadTool.Sessions;
using WadTool.Tests.Characterization;
using WadTool.Tests.Infrastructure;
using WadChange = WadTool.Extensions.WadChange;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// The edits that an extension makes to the destination wad: one step for each, all or nothing, and none while something else works with the wad.
/// </summary>
[TestClass]
public sealed class WadEditsTests
{
    private static readonly WadSlot s_static = new(WadObjectKind.Static, 5);
    private static readonly WadSlot s_otherStatic = new(WadObjectKind.Static, 6);
    private static readonly WadSlot s_freeStatic = new(WadObjectKind.Static, 40);
    private static readonly WadSlot s_sourceStatic = new(WadObjectKind.Static, WadFixture.SourceStaticId);
    private static readonly WadSlot s_movedSprites = new(WadObjectKind.SpriteSequence, 40);
    private static readonly WadSlot s_moveable = new(WadObjectKind.Moveable, WadFixture.RichMoveableId);

    [TestMethod]
    public void AnEditIsOneStepAndOneNotice_AndAnUndoTakesAllOfItBack()
    {
        using var scope = Open();
        Wad2 wad = scope.Wads.Destination;
        string before = WadTextDump.Dump(wad);
        int told = scope.DestinationChanges;
        ExtensionNotices notices = scope.CreateNotices();
        var authors = new List<string?>();

        scope.Messenger.Register<WadChangedMessage>(this, (_, _) => authors.Add(notices.Author));

        WadEditOutcome outcome = scope.CreateEdits("Sorter", notices).Apply(
            "Tidy up",
            new CopyObjects(WadPlace.Source, [new WadCopy(s_sourceStatic), new WadCopy(s_sourceStatic, s_otherStatic)]),
            new DeleteObject(s_otherStatic),
            new MoveObject(s_static, s_freeStatic),
            new SetLighting(s_static, WadLighting.Normals),
            new SetLighting(s_moveable, WadLighting.VertexColors));

        string after = WadTextDump.Dump(wad);
        UndoHistory history = GetHistory(scope);

        Assert.AreEqual((OutcomeKind.Done, null), (outcome.Kind, outcome.Reason));
        CollectionAssert.AreEqual(new[] { s_sourceStatic, s_otherStatic }, outcome.Copied.ToArray());
        CollectionAssert.AreEqual(new uint[] { 6, WadFixture.SourceStaticId, 40 }, wad.Statics.Keys.Select(static id => id.TypeId).ToArray());
        Assert.AreEqual(WadMeshLightingType.Normals, wad.Statics[new WadStaticId(40)].Mesh.LightingType);
        Assert.IsTrue(wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Meshes.All(static mesh => mesh.LightingType == WadMeshLightingType.VertexColors));
        Assert.AreEqual("Sorter: Tidy up", history.UndoDescriptions.Single());
        Assert.IsTrue(scope.Wads.HasUnsavedChanges);
        Assert.AreEqual(1, scope.DestinationChanges - told);
        Assert.AreEqual("test.sorter", authors.Single(), "The extension learns that the change is its own.");

        _ = history.UndoAsync().AsTask().GetAwaiter().GetResult();
        Assert.AreEqual(before, WadTextDump.Dump(wad));
        Assert.IsFalse(scope.Wads.HasUnsavedChanges);
        Assert.IsNull(authors[^1]);

        _ = history.RedoAsync().AsTask().GetAwaiter().GetResult();
        Assert.AreEqual(after, WadTextDump.Dump(wad));
    }

    [TestMethod]
    public void AnEditGivesTheWadThatTheSameWorkByHandGives()
    {
        using var scope = Open();
        using var byHand = Open();
        Wad2 wad = byHand.Wads.Destination;

        WadObjectOperations.RemoveObjects(wad, [new WadStaticId(6)]);
        WadObjectOperations.AssignId(wad, new WadStaticId(5), new WadStaticId(6));
        WadObjectOperations.ConvertLighting(wad, [new WadStaticId(6)], WadMeshLightingType.Normals);
        byHand.Content.CopyObjects(WadArea.Source, byHand.Content.PlanCopy(WadArea.Source, [new(new WadStaticId(WadFixture.SourceStaticId), null)], replace: false, useReferenceLara: false), useReferenceLara: false);

        WadEditOutcome outcome = scope.CreateEdits("Sorter").Apply(
            "Tidy up", new SetLighting(s_static, WadLighting.Normals), new MoveObject(s_static, s_otherStatic), new DeleteObject(s_otherStatic), new CopyObjects(WadPlace.Source, [new(s_sourceStatic)]));

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual(WadTextDump.Dump(wad), WadTextDump.Dump(scope.Wads.Destination));
    }

    [TestMethod]
    public void TwoObjectsSwapTheirSlots_AndACopyIsOfTheObjectAsItWas()
    {
        using var scope = Open();
        Wad2 wad = scope.Wads.Destination;
        (WadStatic first, WadStatic second) = (wad.Statics[new WadStaticId(5)], wad.Statics[new WadStaticId(6)]);
        var lighting = first.Mesh.LightingType;

        WadEditOutcome outcome = scope.CreateEdits("Sorter").Apply(
            "Swap",
            new MoveObject(s_static, s_otherStatic),
            new MoveObject(s_otherStatic, s_static),
            new SetLighting(s_static, WadLighting.Normals),
            new CopyObjects(WadPlace.Destination, [new(s_static, s_freeStatic)]));

        Assert.AreEqual(OutcomeKind.Done, outcome.Kind, outcome.Reason);
        Assert.AreEqual((first.Mesh.Name, WadMeshLightingType.Normals), (wad.Statics[new WadStaticId(6)].Mesh.Name, wad.Statics[new WadStaticId(6)].Mesh.LightingType));
        Assert.AreEqual(second.Mesh.Name, wad.Statics[new WadStaticId(5)].Mesh.Name);
        Assert.AreEqual((first.Mesh.Name, lighting), (wad.Statics[new WadStaticId(40)].Mesh.Name, wad.Statics[new WadStaticId(40)].Mesh.LightingType));
    }

    [TestMethod]
    public void OneWrongChange_AndNothingIsDone()
    {
        using var scope = Open();
        Wad2 wad = scope.Wads.Destination;
        IWadEdits edits = scope.CreateEdits("Sorter");
        string before = WadTextDump.Dump(wad);
        int told = scope.DestinationChanges;
        (WadChange Change, string Reason)[] wrong =
        [
            (new DeleteObject(s_freeStatic), "The wad has no object in the slot"),
            (new DeleteObject(s_moveable), "Two changes do the same"),
            (new MoveObject(s_static, s_otherStatic), "is occupied after the edit."),
            (new MoveObject(s_static, new WadSlot(WadObjectKind.Moveable, 40)), "is for another kind of object."),
            (new SetLighting(s_freeStatic, WadLighting.Normals), "The wad has no object in the slot"),
            (new SetLighting(s_moveable, WadLighting.Normals), "Two changes do the same"),
            (new SetStatic(s_freeStatic), "a new static needs a mesh."),
            (new SetStatic(s_moveable), "is for another kind of object."),
            (new SetStatic(s_static) { Mesh = new OtherMesh() }, "The mesh was not read or made by WadTool."),
            (new CopyObjects(WadPlace.Source, [new(s_sourceStatic, s_static)]), "is occupied."),
            (new CopyObjects(WadPlace.Source, [new(s_sourceStatic, s_static), new(s_sourceStatic, s_static)]) { Replace = true }, "Two objects would be copied"),
            (new CopyObjects(WadPlace.Source, [new(s_static)]), "has no object in the slot"),
            (new CopyObjects(WadPlace.Source, [new(s_sourceStatic, s_movedSprites)]) { Replace = true }, "another kind")
        ];

        scope.Workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadStaticId(5) };

        foreach ((WadChange change, string reason) in wrong)
        {
            WadEditOutcome outcome = edits.Apply("Tidy up", new SetLighting(s_otherStatic, WadLighting.VertexColors), new DeleteObject(s_moveable), change);

            Assert.AreEqual((OutcomeKind.Refused, RefusalKind.NotPossible, 2), (outcome.Kind, outcome.Refusal, outcome.RefusedChange), $"{change}: {outcome.Reason}");
            StringAssert.Contains(outcome.Reason, reason);
            Assert.AreEqual(before, WadTextDump.Dump(wad), change.ToString());
        }

        Assert.AreEqual(0, GetHistory(scope).UndoDescriptions.Count);
        Assert.IsFalse(scope.Wads.HasUnsavedChanges);
        Assert.AreEqual(told, scope.DestinationChanges);
        Assert.AreEqual(new WadStaticId(5), scope.Workspace.MainSelection?.Id);
        Assert.AreEqual(OutcomeKind.Done, edits.Apply("Try again", new DeleteObject(s_static)).Kind);
    }

    [TestMethod]
    public void AnEditThatChangesNothing_IsNoStep()
    {
        using var scope = Open();

        WadEditOutcome outcome = scope.CreateEdits("Sorter").Apply("Light", new SetLighting(s_static, WadLighting.VertexColors), new MoveObject(s_static, s_static), new SetStatic(s_otherStatic));

        Assert.AreEqual((OutcomeKind.Unchanged, null), (outcome.Kind, outcome.Reason));
        Assert.AreEqual(0, GetHistory(scope).UndoDescriptions.Count);
        Assert.IsFalse(scope.Wads.HasUnsavedChanges);
    }

    [TestMethod]
    public void ACopyReplacesAnObjectOnlyWhenItSaysSo_AndNeverOneThatTheEditHasPlaced()
    {
        using var scope = Open();
        IWadEdits edits = scope.CreateEdits("Sorter");
        var copy = new CopyObjects(WadPlace.Source, [new(s_sourceStatic, s_static)]);
        WadStatic old = scope.Wads.Destination.Statics[new WadStaticId(5)];

        Assert.AreEqual(OutcomeKind.Refused, edits.Apply("Copy", copy).Kind);
        Assert.AreSame(old, scope.Wads.Destination.Statics[new WadStaticId(5)]);

        WadEditOutcome placed = edits.Apply("Copy", copy with { Replace = true }, new DeleteObject(s_static), new MoveObject(s_otherStatic, s_static));
        Assert.AreEqual((RefusalKind.NotPossible, 0), (placed.Refusal, placed.RefusedChange));

        Assert.AreEqual(OutcomeKind.Done, edits.Apply("Copy", copy with { Replace = true }).Kind);
        Assert.AreNotSame(old, scope.Wads.Destination.Statics[new WadStaticId(5)]);
    }

    [TestMethod]
    public void TheSelectionFollowsAMovedObject_AndLeavesADeletedOne()
    {
        using var scope = Open();
        IWadWorkspace workspace = scope.Workspace;
        IWadEdits edits = scope.CreateEdits("Sorter");

        workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadStaticId(5) };
        edits.Apply("Move", new MoveObject(s_static, s_freeStatic));
        Assert.AreEqual(new WadStaticId(40), workspace.MainSelection?.Id);

        edits.Apply("Delete", new DeleteObject(s_freeStatic));
        Assert.IsNull(workspace.MainSelection);
    }

    [TestMethod]
    public void AnEditForAnotherStateOfTheWad_IsRefused()
    {
        using var scope = Open();
        IWadEdits edits = scope.CreateEdits("Sorter");
        WadEditOutcome first = edits.Apply("Light", new SetLighting(s_static, WadLighting.Normals));

        WadEditOutcome second = Apply(first.Revision, new SetLighting(s_otherStatic, WadLighting.VertexColors));
        Assert.AreEqual(OutcomeKind.Done, second.Kind, "The outcome of one edit is what the next one expects.");

        WadEditOutcome late = Apply(first.Revision, new DeleteObject(s_static));
        Assert.AreEqual((RefusalKind.Changed, "The wad has changed since the extension read it."), (late.Refusal, late.Reason));

        // The same content in a new file is another wad.
        scope.Wads.Destination = WadFixture.Create();
        Assert.AreEqual(RefusalKind.Changed, Apply(second.Revision, new DeleteObject(s_static)).Refusal);
        Assert.IsTrue(scope.Wads.Destination.Statics.ContainsKey(new WadStaticId(5)));

        Assert.ThrowsException<TaskCanceledException>(() => edits.ApplyAsync(new WadEdit("Never", [new DeleteObject(s_static)]), new CancellationToken(canceled: true)).GetAwaiter().GetResult());
        Assert.ThrowsException<ArgumentException>(() => edits.Apply(" "));

        WadEditOutcome Apply(long expected, params WadChange[] changes)
            => edits.ApplyAsync(new WadEdit("Tidy up", changes) { ExpectedRevision = expected }).GetAwaiter().GetResult();
    }

    [TestMethod]
    public void WhileSomethingElseWorksWithTheWad_NoEditBegins()
    {
        using var scope = Open();
        IWadEdits edits = scope.CreateEdits("Sorter");
        WadChange delete = new DeleteObject(s_static);

        WadHistory.Of(scope.Workspace.Destination!).RunRecorded("StepRemoveObjects", () =>
        {
            AssertRefused(RefusalKind.Busy, "Another change of the destination wad is running.");

            return true;
        });

        using (scope.OpenEditor(new WadStaticId(5)))
            AssertRefused(RefusalKind.Busy, "Close the window that is open over the main window of WadTool first.");

        Assert.IsTrue(scope.Wads.Destination.Statics.ContainsKey(new WadStaticId(5)));

        scope.Wads.Source = null;
        delete = new CopyObjects(WadPlace.Source, [new(s_sourceStatic)]);
        AssertRefused(RefusalKind.NothingOpen, "No wad is open in the place to copy from.");

        scope.Wads.Destination = null;
        AssertRefused(RefusalKind.NothingOpen, "No destination wad is open.");

        void AssertRefused(RefusalKind kind, string reason)
        {
            WadEditOutcome outcome = edits.Apply("Delete", delete);

            Assert.AreEqual((OutcomeKind.Refused, kind, reason), (outcome.Kind, outcome.Refusal, outcome.Reason));
        }
    }

    [TestMethod]
    [Timeout(60000)]
    public void WhileAnEditorIsOpen_NoCommandOfTheProgramRunsForAnExtension()
        => StaUiThread.Run(static () =>
        {
            using var host = new WadToolTestHost();
            host.Wads.Destination = WadFixture.Create();
            host.Provider.GetRequiredService<ExtensionProgram>().AnnounceReady();
            host.RemoveObjects(new WadStaticId(6));
            string before = WadTextDump.Dump(host.Wads.Destination);

            using (host.OpenEditor(new WadStaticId(5)))
                Assert.AreEqual(new CommandOutcome(CommandOutcomeKind.Unavailable) { Reason = "Close the window that is open over the main window of WadTool first." }, Undo(host));

            Assert.AreEqual(before, WadTextDump.Dump(host.Wads.Destination));
            Assert.AreEqual(CommandOutcomeKind.Done, Undo(host).Kind);
            Assert.AreNotEqual(before, WadTextDump.Dump(host.Wads.Destination));
        });

    [TestMethod]
    [Timeout(60000)]
    public void WhileTheLuaPropertiesAreOpen_NoCommandOfTheProgramRunsForAnExtension()
        => StaUiThread.Run(static () =>
        {
            using var host = new WadToolTestHost(realDialogs: true);
            using var services = new LocatedServices(host.Provider);
            host.Wads.Destination = WadFixture.Create();
            host.Provider.GetRequiredService<ExtensionProgram>().AnnounceReady();
            host.RemoveObjects(new WadStaticId(6));

            CommandOutcome? outcome = null;
            using var dialog = new DialogAnswer<LuaPropertiesWindowViewModel>(dialog =>
            {
                try
                {
                    outcome = Undo(host);
                }
                finally
                {
                    dialog.CancelCommand.Execute(null);
                }
            });

            LuaPropertiesLaunch.EditLuaProperties(host.Workspace.Destination, host.Dialogs.Owner);

            Assert.IsTrue(dialog.WasAsked);
            Assert.AreEqual(new CommandOutcome(CommandOutcomeKind.Unavailable) { Reason = "Close the window that is open over the main window of WadTool first." }, outcome);
            Assert.AreEqual(CommandOutcomeKind.Done, Undo(host).Kind);
        });

    private static CommandOutcome Undo(WadToolTestHost host)
    {
        Task<CommandOutcome> run = host.Provider.GetRequiredService<IProgramCommands>().RunAsync("edit.undo");

        while (!run.IsCompleted)
            Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);

        return run.GetAwaiter().GetResult();
    }

    private static ToolScope Open()
    {
        var scope = new ToolScope { Wads = { Destination = WadFixture.Create(), Source = WadFixture.CreateSource() } };

        scope.Wads.MarkSaved();

        return scope;
    }

    private static UndoHistory GetHistory(ToolScope scope)
        => WadHistory.Of(scope.Workspace.Destination!).History;

    /// <summary>A mesh that does not come from WadTool.</summary>
    private sealed class OtherMesh : IWadMesh
    {
        public string Name => "Other";

        public int PolygonCount => 1;

        public ExtensionMesh Read()
            => new([], []);
    }
}
