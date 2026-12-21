using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Undo;
using TestSupport;
using TombLib.Wad;
using WadTool.History;
using WadTool.Sessions;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.History;

/// <summary>
/// The undo history of a wad belongs to the session of the wad: it ends with the session when another wad becomes the destination, the history of the new wad starts empty and is
/// the one that the undo commands follow, a history that starts after the wad was marked unsaved keeps the mark over an undo, and so does a change that no step holds; an editor
/// that marks the wad ends the history with a barrier.
/// </summary>
[TestClass]
public sealed class WadHistoryTests
{
    private static readonly IReadOnlyList<IWadObjectId> s_static = [new WadStaticId(5)];
    private static readonly IReadOnlyList<IWadObjectId> s_otherStatic = [new WadStaticId(6)];

    [TestMethod]
    public void AReplacedDestinationTakesItsHistoryOutOfTheTracker_AndTheNextWadStartsAnEmptyOne()
    {
        using var scope = new ToolScope { Destination = WadFixture.Create() };
        var tracker = scope.Services.GetRequiredService<UndoTracker>();
        var workspace = scope.Services.GetRequiredService<IWadWorkspace>();
        WadSession first = workspace.Destination!;

        scope.Shell.RemoveObjects(s_static);

        UndoHistory firstHistory = WadHistory.Of(first).History;

        Assert.AreSame(firstHistory, tracker.ActiveHistory);
        Assert.IsTrue(firstHistory.CanUndo);

        scope.Destination = WadFixture.Create();

        Assert.IsTrue(first.IsClosed);
        Assert.IsFalse(tracker.TryGetHistory(first, out _), "The steps of the old wad went with its session.");
        Assert.IsNull(tracker.ActiveHistory, "No history is active until the new wad has one.");

        scope.Shell.RemoveObjects(s_static);

        UndoHistory secondHistory = WadHistory.Of(workspace.Destination!).History;

        Assert.AreSame(secondHistory, tracker.ActiveHistory);
        Assert.AreEqual(1, secondHistory.UndoDescriptions.Count);
    }

    [TestMethod]
    public void OpeningASourceLeavesTheHistoryOfTheDestination()
    {
        using var scope = new ToolScope { Destination = WadFixture.Create() };
        var tracker = scope.Services.GetRequiredService<UndoTracker>();

        scope.Shell.RemoveObjects(s_static);

        UndoHistory history = tracker.ActiveHistory!;

        scope.Source = WadFixture.CreateSource();
        scope.Source = WadFixture.CreateSource();

        Assert.AreSame(history, tracker.ActiveHistory);
        Assert.IsTrue(history.CanUndo);
    }

    [TestMethod]
    public void AHistoryThatStartsOnAnUnsavedWad_KeepsTheMarkOverAnUndo()
    {
        // A wad that was opened without a save point (a new wad at the start of the program) is unsaved before its first step.
        using var scope = new ToolScope { Destination = WadFixture.Create() };
        var tracker = scope.Services.GetRequiredService<UndoTracker>();

        Assert.IsTrue(scope.Tool.HasUnsavedChanges);

        scope.Shell.RemoveObjects(s_static);
        _ = tracker.ActiveHistory!.UndoAsync().AsTask().GetAwaiter().GetResult();

        Assert.IsTrue(scope.Tool.HasUnsavedChanges, "No saved point lies behind the first step.");

        scope.Tool.ToggleUnsavedChanges(false);
        scope.Shell.RemoveObjects(s_otherStatic);
        _ = tracker.ActiveHistory!.UndoAsync().AsTask().GetAwaiter().GetResult();

        Assert.IsFalse(scope.Tool.HasUnsavedChanges, "The undo went back to the saved point.");
    }

    [TestMethod]
    public void AChangeThatNoStepHoldsKeepsTheMarkOverAnUndo_AlsoWhenTheWadWasUnsavedAlready()
    {
        using var scope = new ToolScope { Destination = WadFixture.Create() };
        var tracker = scope.Services.GetRequiredService<UndoTracker>();

        scope.Tool.ToggleUnsavedChanges(false);
        scope.Shell.RemoveObjects(s_static);

        Assert.IsTrue(scope.Tool.HasUnsavedChanges);

        // The notes of the wad change while it is unsaved already: the mark is set again, and the history hears it.
        scope.Tool.ToggleUnsavedChanges();
        _ = tracker.ActiveHistory!.UndoAsync().AsTask().GetAwaiter().GetResult();

        Assert.IsTrue(scope.Tool.HasUnsavedChanges, "The undo took back the step, and the change that no step holds is still in the wad.");
    }

    [TestMethod]
    public void AnEditorThatMarksTheWadEndsTheHistoryWithABarrier_AndOneThatChangesNothingKeepsIt()
    {
        using var scope = new ToolScope { Destination = WadFixture.Create(), Source = WadFixture.CreateSource() };
        WadSession destination = scope.Workspace.Destination!;

        scope.Shell.RemoveObjects(s_static);

        WadHistory history = WadHistory.Of(destination);

        history.RunUnrecorded("BarrierEditObject", static () => { });

        Assert.IsTrue(history.History.CanUndo, "An editor that was closed without a change leaves the history.");

        history.RunUnrecorded("BarrierEditObject", () => scope.Tool.WadChanged(WadArea.Source));

        Assert.IsTrue(history.History.CanUndo, "A change of the source is no change of the destination.");

        history.RunUnrecorded("BarrierEditObject", () => scope.Tool.ToggleUnsavedChanges());

        Assert.IsFalse(history.History.CanUndo);
        Assert.IsNotNull(history.History.BarrierDescription);
    }
}
