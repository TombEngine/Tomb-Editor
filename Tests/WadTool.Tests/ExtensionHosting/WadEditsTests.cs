using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Undo;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using TestSupport;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Wad;
using WadTool.ExtensionHosting;
using WadTool.Extensions;
using WadTool.Features.Dialogs.LuaProperties;
using WadTool.History;
using WadTool.Sessions;
using WadTool.Tests.Characterization;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// The changes that an extension makes to the destination wad: one step for each, all or nothing, and none while something else works with the wad.
/// </summary>
[TestClass]
public sealed class WadEditsTests
{
    private static readonly WadSlot s_static = new(WadObjectKind.Static, 5);
    private static readonly WadSlot s_otherStatic = new(WadObjectKind.Static, 6);
    private static readonly WadSlot s_freeStatic = new(WadObjectKind.Static, 40);
    private static readonly WadSlot s_sourceStatic = new(WadObjectKind.Static, WadFixture.SourceStaticId);
    private static readonly WadSlot s_moveable = new(WadObjectKind.Moveable, WadFixture.RichMoveableId);

    [TestMethod]
    public void AChangeIsOneStepAndOneNotice_AndAnUndoTakesAllOfItBack()
    {
        using var scope = Open();
        Wad2 wad = scope.Wads.Destination;
        string before = WadTextDump.Dump(wad);
        int notices = scope.DestinationChanges;
        IReadOnlyList<WadSlot> copied = [];

        WadEditOutcome outcome = Create(scope).Run("Tidy up", edit =>
        {
            edit.Delete(s_otherStatic);
            edit.Move(s_static, s_freeStatic);
            edit.SetLighting(s_freeStatic, WadLighting.Dynamic);
            edit.SetLighting(s_moveable, WadLighting.Static);
            copied = edit.Copy(WadPlace.Source, [new WadCopy(s_sourceStatic), new WadCopy(s_sourceStatic, s_otherStatic)]);
        });

        string after = WadTextDump.Dump(wad);
        UndoHistory history = GetHistory(scope);

        Assert.AreEqual(new WadEditOutcome(WadEditOutcomeKind.Done), outcome);
        CollectionAssert.AreEqual(new[] { s_sourceStatic, s_otherStatic }, copied.ToArray());
        CollectionAssert.AreEqual(new uint[] { 6, WadFixture.SourceStaticId, 40 }, wad.Statics.Keys.Select(static id => id.TypeId).ToArray());
        Assert.AreEqual(WadMeshLightingType.Normals, wad.Statics[new WadStaticId(40)].Mesh.LightingType);
        Assert.IsTrue(wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)].Meshes.All(static mesh => mesh.LightingType == WadMeshLightingType.VertexColors));
        Assert.AreEqual("Sorter: Tidy up", history.UndoDescriptions.Single());
        Assert.IsTrue(scope.Wads.HasUnsavedChanges);
        Assert.AreEqual(1, scope.DestinationChanges - notices);

        _ = history.UndoAsync().AsTask().GetAwaiter().GetResult();
        Assert.AreEqual(before, WadTextDump.Dump(wad));
        Assert.IsFalse(scope.Wads.HasUnsavedChanges);

        _ = history.RedoAsync().AsTask().GetAwaiter().GetResult();
        Assert.AreEqual(after, WadTextDump.Dump(wad));
    }

    [TestMethod]
    public void AChangeThatFails_LeavesTheWadAsItWas()
    {
        using var scope = Open();
        Wad2 wad = scope.Wads.Destination;
        string before = WadTextDump.Dump(wad);

        int notices = scope.DestinationChanges;

        scope.Workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadStaticId(5) };

        Assert.ThrowsException<ArgumentException>(() => Create(scope).Run("Tidy up", static edit =>
        {
            edit.SetLighting(s_static, WadLighting.Dynamic);
            edit.SetLighting(s_moveable, WadLighting.Static);
            edit.Delete(s_static);
            edit.Copy(WadPlace.Source, [new WadCopy(s_sourceStatic, s_static)]);
            edit.Copy(WadPlace.Source, [new WadCopy(s_sourceStatic, s_otherStatic)]);
        }));

        Assert.AreEqual(before, WadTextDump.Dump(wad));
        Assert.AreEqual(0, GetHistory(scope).UndoDescriptions.Count);
        Assert.IsFalse(scope.Wads.HasUnsavedChanges);
        Assert.AreEqual(notices, scope.DestinationChanges);
        Assert.AreEqual(new WadStaticId(5), scope.Workspace.MainSelection?.Id);
        Assert.AreEqual(WadEditOutcomeKind.Done, Create(scope).Run("Try again", static edit => edit.Delete(s_static)).Kind);
    }

    [TestMethod]
    public void AChangeThatChangesNothing_IsNoStep()
    {
        using var scope = Open();

        WadEditOutcome outcome = Create(scope).Run("Light", static edit => edit.SetLighting(s_static, WadLighting.Static));

        Assert.AreEqual(WadEditOutcomeKind.Unchanged, outcome.Kind);
        Assert.AreEqual(0, GetHistory(scope).UndoDescriptions.Count);
        Assert.IsFalse(scope.Wads.HasUnsavedChanges);
    }

    [TestMethod]
    public void ACopyReplacesAnObjectOnlyWhenItSaysSo()
    {
        using var scope = Open();
        WadCopy copy = new(s_sourceStatic, s_static);
        WadStatic old = scope.Wads.Destination.Statics[new WadStaticId(5)];

        Assert.ThrowsException<ArgumentException>(() => Create(scope).Run("Copy", edit => edit.Copy(WadPlace.Source, [copy])));
        Assert.AreSame(old, scope.Wads.Destination.Statics[new WadStaticId(5)]);

        Create(scope).Run("Copy", edit => edit.Copy(WadPlace.Source, [copy], new WadCopyOptions { Replace = true }));
        Assert.AreNotSame(old, scope.Wads.Destination.Statics[new WadStaticId(5)]);
    }

    [TestMethod]
    public void TheSelectionFollowsAMovedObject_AndLeavesADeletedOne()
    {
        using var scope = Open();
        IWadWorkspace workspace = scope.Workspace;

        workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = new WadStaticId(5) };
        Create(scope).Run("Move", static edit => edit.Move(s_static, s_freeStatic));
        Assert.AreEqual(new WadStaticId(40), workspace.MainSelection?.Id);

        Create(scope).Run("Delete", static edit => edit.Delete(s_freeStatic));
        Assert.IsNull(workspace.MainSelection);
    }

    [TestMethod]
    public void WhileSomethingElseWorksWithTheWad_NoChangeBegins()
    {
        using var scope = Open();
        WadEdits edits = Create(scope);
        WadEditOutcome? inner = null;
        IWadEdit? kept = null;

        edits.Run("Outer", edit =>
        {
            kept = edit;
            inner = edits.Run("Inner", static edit => edit.Delete(s_static));
        });
        AssertUnavailable(inner!, "Another change of the destination wad is running.");
        Assert.ThrowsException<InvalidOperationException>(() => kept!.Delete(s_static), "The change has ended.");

        using (scope.OpenEditor(new WadStaticId(5)))
            AssertUnavailable(edits.Run("Delete", static edit => edit.Delete(s_static)), "Close the window that is open over the main window of WadTool first.");

        Assert.IsTrue(scope.Wads.Destination.Statics.ContainsKey(new WadStaticId(5)));

        scope.Wads.Destination = null;
        AssertUnavailable(edits.Run("Delete", static edit => edit.Delete(s_static)), "No destination wad is open.");

        static void AssertUnavailable(WadEditOutcome outcome, string reason)
            => Assert.AreEqual(new WadEditOutcome(WadEditOutcomeKind.Unavailable, reason), outcome);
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

            LuaPropertiesLaunch.EditLuaProperties(host.Workspace.Destination, host.Notifications, host.Dialogs.Owner);

            Assert.IsTrue(dialog.WasAsked);
            Assert.AreEqual(new CommandOutcome(CommandOutcomeKind.Unavailable, "Close the window that is open over the main window of WadTool first."), outcome);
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

    private static WadEdits Create(ToolScope scope)
        => ActivatorUtilities.CreateInstance<WadEdits>(scope.Services, ExtensionServiceAccess.Describe("Sorter"), new ExtensionNotices(new WadToolExtensionMessages(scope.Notifications)));

    private static UndoHistory GetHistory(ToolScope scope)
        => WadHistory.Of(scope.Workspace.Destination!).History;
}
