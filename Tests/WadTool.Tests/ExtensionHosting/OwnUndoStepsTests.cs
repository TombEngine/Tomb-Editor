using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Undo;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TestSupport;
using TombLib.Extensions;
using TombLib.Wad;
using WadTool.Extensions;
using WadTool.History;
using WadTool.Operations;
using WadTool.Sessions;
using WadTool.Tests.Characterization;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.ExtensionHosting;

/// <summary>
/// The steps that an extension makes outside a command: several edits as one, the list that tells its own from the others, and the undo of its newest one.
/// </summary>
[TestClass]
public sealed class OwnUndoStepsTests
{
    [TestMethod]
    public void AGroup_IsOneStepAcrossItsWaits_UntilTheUserDoesSomething()
    {
        using ToolScope scope = Open();
        IWadEdits edits = scope.CreateEdits("Sorter");
        UndoHistory history = GetHistory(scope);
        string before = Dump(scope);
        var pause = new TaskCompletionSource();
        var second = new TaskCompletionSource();

        Task group = edits.RunGroupAsync("Sort the slots", async () =>
        {
            Move(edits, 5, 40);
            await pause.Task;
            Move(edits, 40, 41);
            await second.Task;
            Move(edits, 41, 42);
        });

        Assert.IsTrue(scope.Wads.Destination.Statics.ContainsKey(new WadStaticId(40)), "The wad has each edit at once.");
        pause.SetResult();
        CollectionAssert.AreEqual(new[] { new UndoStep("Sorter: Sort the slots", true) }, Read(edits));

        string after = Dump(scope);

        Undo(history);
        Assert.AreEqual(before, Dump(scope));
        Assert.AreEqual(UndoOutcome.Applied, history.RedoAsync().AsTask().GetAwaiter().GetResult().Outcome);
        Assert.AreEqual(after, Dump(scope));

        RemoveByHand(scope, 6);
        second.SetResult();
        Assert.IsTrue(group.IsCompletedSuccessfully);
        CollectionAssert.AreEqual(new[] { true, false, true }, Read(edits).Select(static step => step.IsOwn).ToArray());
        Undo(history);
        Undo(history);
        Assert.AreEqual(after, Dump(scope));
    }

    [TestMethod]
    public void AGroupThatFails_LeavesAStep_WhichTheExtensionCanTakeBack()
    {
        using ToolScope scope = Open();
        IWadEdits edits = scope.CreateEdits("Sorter");
        string before = Dump(scope);

        Assert.ThrowsException<InvalidDataException>(() => edits.RunGroupAsync("Sort the slots", () =>
        {
            Move(edits, 5, 40);
            Move(edits, 40, 41);

            throw new InvalidDataException();
        }).GetAwaiter().GetResult());

        Move(edits, 41, 42);
        Assert.AreEqual(2, Read(edits).Length, "The step of the group is closed.");
        Assert.AreEqual(OutcomeKind.Done, UndoOwn(edits).Kind);
        Assert.AreEqual(OutcomeKind.Done, UndoOwn(edits).Kind);
        Assert.AreEqual(before, Dump(scope));
        Assert.IsFalse(scope.Wads.HasUnsavedChanges);
        Assert.AreEqual(RefusalKind.NotPossible, UndoOwn(edits).Refusal);
    }

    [TestMethod]
    public void AGroup_DoesNotGoOnInAnotherWad()
    {
        using ToolScope scope = Open();
        IWadEdits edits = scope.CreateEdits("Sorter");
        var pause = new TaskCompletionSource();
        WadEditOutcome? late = null;

        Task group = edits.RunGroupAsync("Sort the slots", async () =>
        {
            Move(edits, 5, 40);
            await pause.Task;
            late = edits.ApplyAsync(new WadEdit("Late", [new DeleteObject(Static(5))])).Result;
        });

        scope.Wads.Destination = WadFixture.Create();
        scope.Wads.MarkSaved();

        string before = Dump(scope);

        pause.SetResult();
        Assert.IsTrue(group.IsCompletedSuccessfully);
        Assert.AreEqual((RefusalKind.NothingOpen, "The wad that these changes belong to is not open any more."), (late!.Refusal, late.Reason));
        Assert.AreEqual(before, Dump(scope));
        Move(edits, 5, 40);
    }

    [TestMethod]
    public void OnlyTheNewestStep_AndOnlyTheOwnOne_IsUndone()
    {
        const string Refusal = "The newest undo step was not made by this extension.";

        using ToolScope scope = Open();
        IWadEdits edits = scope.CreateEdits("Sorter");
        IWadEdits other = scope.CreateEdits("Other");
        string before = Dump(scope);

        Move(edits, 5, 40);
        Assert.AreEqual((RefusalKind.NotPossible, Refusal), Describe(UndoOwn(other)));

        RemoveByHand(scope, 6);
        Assert.AreEqual((RefusalKind.NotPossible, Refusal), Describe(UndoOwn(edits)));
        Assert.IsTrue(scope.Wads.HasUnsavedChanges);

        Undo(GetHistory(scope));
        Assert.AreEqual(OutcomeKind.Done, UndoOwn(edits).Kind);
        Assert.AreEqual(before, Dump(scope));
        Assert.IsFalse(scope.Wads.HasUnsavedChanges, "It is the undo of the user, back to the saved wad.");

        static (RefusalKind?, string?) Describe(WadEditOutcome outcome)
            => (outcome.Refusal, outcome.Reason);
    }

    private static ToolScope Open()
    {
        var scope = new ToolScope();

        scope.Wads.Destination = WadFixture.Create();
        scope.Wads.MarkSaved();

        return scope;
    }

    private static UndoHistory GetHistory(ToolScope scope)
        => WadHistory.Of(scope.Workspace.Destination!).History;

    private static string Dump(ToolScope scope)
        => WadTextDump.Dump(scope.Wads.Destination);

    private static WadSlot Static(uint number)
        => new(WadObjectKind.Static, number);

    private static void Move(IWadEdits edits, uint from, uint to)
        => Assert.AreEqual(OutcomeKind.Done, edits.Apply("Move", new MoveObject(Static(from), Static(to))).Kind);

    private static WadEditOutcome UndoOwn(IWadEdits edits)
        => edits.UndoOwnAsync().GetAwaiter().GetResult();

    private static UndoStep[] Read(IWadEdits edits)
        => [.. edits.ReadUndoStepsAsync().GetAwaiter().GetResult()];

    private static void Undo(UndoHistory history)
        => Assert.AreEqual(UndoOutcome.Applied, history.UndoAsync().AsTask().GetAwaiter().GetResult().Outcome);

    private static void RemoveByHand(ToolScope scope, uint number)
    {
        using WadTool.History.WadChange change = WadHistory.Of(scope.Workspace.Destination!).Begin("StepRemoveObjects");

        WadObjectOperations.RemoveObjects(scope.Wads.Destination, [new WadStaticId(number)]);
        Assert.IsTrue(change.Commit(() => scope.Wads.NotifyChanged(WadArea.Destination)));
    }
}
