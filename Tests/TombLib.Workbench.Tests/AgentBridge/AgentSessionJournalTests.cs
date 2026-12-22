using TombLib.Workbench.AgentBridge;

namespace TombLib.Workbench.Tests.AgentBridge;

/// <summary>
/// The journal of the undo steps of an agent session: the steps in the order they were made, their undo and redo by whoever played them, the steps that left the history, the
/// start of a session that drops the steps of the one before (and the notice of a start that comes after the first step), and the cap on the steps that it keeps.
/// </summary>
[TestClass]
public class AgentSessionJournalTests
{
    [TestMethod]
    public void TheStepsAreKeptInOrder_AndAnUndoOrARedoOfThemIsFollowedWithWhoPlayedIt()
    {
        var journal = new AgentSessionJournal<string>();
        object first = new();
        object second = new();

        journal.Record(first, "Agent: Add room", "rooms.add", "room 3");
        journal.Record(second, "Agent: Raise floor", "geometry.raise", "room 3");
        journal.Played(second, undo: true, AgentRunOrigin.AgentAuthor);
        journal.Played(second, undo: false, AgentRunOrigin.UserAuthor);
        journal.Played(first, undo: true, AgentRunOrigin.UserAuthor);

        AgentSessionJournalSnapshot<string> snapshot = journal.Read();

        Assert.IsTrue(snapshot.IsOpen, "The first step opens a session.");
        CollectionAssert.AreEqual(new[] { 1, 2 }, snapshot.Steps.Select(static step => step.Number).ToArray());
        Assert.AreEqual(new AgentSessionStep<string>(1, "Agent: Add room", "rooms.add", "room 3", AgentStepState.Undone, 1, 0, AgentRunOrigin.UserAuthor, true), snapshot.Steps[0]);
        Assert.AreEqual(new AgentSessionStep<string>(2, "Agent: Raise floor", "geometry.raise", "room 3", AgentStepState.Applied, 1, 1, AgentRunOrigin.UserAuthor, true), snapshot.Steps[1]);
    }

    [TestMethod]
    public void AStepThatLeftTheHistoryKeepsItsState_AndTheStepsThatTheJournalDidNotRecordAreIgnored()
    {
        var journal = new AgentSessionJournal<string>();
        object undone = new();
        object applied = new();
        object ofTheUser = new();

        journal.Record(undone, "Agent: Delete objects", "objects.delete", string.Empty);
        journal.Record(applied, "Agent: Add light", "lights.add", string.Empty);
        journal.Played(undone, undo: true, AgentRunOrigin.UserAuthor);

        // A step of the user ends the redo list, and the oldest step falls out of an undo list that is full.
        journal.Played(ofTheUser, undo: true, AgentRunOrigin.UserAuthor);
        journal.Left(ofTheUser);
        journal.Left(undone);
        journal.Left(applied);

        // A step that left is no longer followed, so a later object that the history hands out cannot change it.
        journal.Played(undone, undo: false, AgentRunOrigin.UserAuthor);

        IReadOnlyList<AgentSessionStep<string>> steps = journal.Read().Steps;

        Assert.AreEqual(2, steps.Count, "Only the steps of the agent are listed.");
        Assert.AreEqual((AgentStepState.Undone, false, 0), (steps[0].State, steps[0].InUndoHistory, steps[0].RedoCount), "Undone, and it can no longer be redone.");
        Assert.AreEqual((AgentStepState.Applied, false), (steps[1].State, steps[1].InUndoHistory), "Applied, and it can no longer be undone.");
    }

    [TestMethod]
    public void ANewSessionDropsTheStepsOfTheOneBefore_AndANoticeOfItsStartAfterItsFirstStepKeepsThatStep()
    {
        var journal = new AgentSessionJournal<string>();

        journal.Begin();
        journal.Record(new object(), "Agent: Add room", null, string.Empty);
        journal.End();

        AgentSessionJournalSnapshot<string> ended = journal.Read();

        Assert.IsFalse(ended.IsOpen);
        Assert.AreEqual(1, ended.Steps.Count, "The steps of a session that ended stay readable.");

        // The next session makes its first step before the notice of its start reaches the journal.
        journal.Record(new object(), "Agent: Move room", null, string.Empty);
        journal.Begin();

        AgentSessionJournalSnapshot<string> next = journal.Read();

        Assert.IsTrue(next.IsOpen);
        Assert.AreEqual("Agent: Move room", next.Steps.Single().Title, "The step of the session before is gone, the first step of this one stays.");
        Assert.AreEqual(1, next.Steps.Single().Number, "The numbers start again with the session.");

        journal.End();
        journal.Begin();

        Assert.AreEqual(0, journal.Read().Steps.Count, "A session that starts before its first step starts empty.");
    }

    [TestMethod]
    public void TheJournalKeepsTheNewestStepsUpToItsCapacity_AndCountsTheOnesItDropped()
    {
        var journal = new AgentSessionJournal<string>(capacity: 2);
        object oldest = new();

        journal.Record(oldest, "Agent: one", null, string.Empty);
        journal.Record(new object(), "Agent: two", null, string.Empty);
        journal.Record(new object(), "Agent: three", null, string.Empty);
        journal.Played(oldest, undo: true, AgentRunOrigin.UserAuthor);

        AgentSessionJournalSnapshot<string> snapshot = journal.Read();

        Assert.AreEqual(1, snapshot.DroppedCount);
        CollectionAssert.AreEqual(new[] { 2, 3 }, snapshot.Steps.Select(static step => step.Number).ToArray(), "The numbers go on past the dropped step.");
        Assert.IsTrue(snapshot.Steps.All(static step => step.State is AgentStepState.Applied), "An undo of the dropped step changes no step that is kept.");
        _ = Assert.ThrowsException<ArgumentOutOfRangeException>(static () => new AgentSessionJournal<string>(capacity: 0));
    }
}
