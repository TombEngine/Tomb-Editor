using TombEditor.LevelProblems;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;

namespace TombEditor.Tests.LevelProblems;

/// <summary>The messages that the user ignores, with their notes: each edit is one undo step that comes back exactly, and an edit that changes nothing leaves no step and no unsaved change.</summary>
[TestClass]
public sealed class IgnoredFindingEditsTests
{
    [TestMethod]
    public void OneStepTakesBackWhatWasIgnoredInSeveralRooms_AndTheRedoIgnoresItAgain()
    {
        using Workspace workspace = CreateWorkspace(out Room other);
        var edits = workspace.Get<IgnoredFindingEdits>();
        LevelFinding[] findings = [Finding("A.One", workspace.Room), Finding("A.Two", other), Finding("A.Two", null)];

        edits.Ignore(findings, inRoom: true, "  a platform\nmoves here ");

        AssertIgnored(string.Empty, "A.One: a platform moves here", "A.Two: a platform moves here");
        Assert.IsTrue(workspace.Document.HasUnsavedChanges);

        workspace.Undo.Undo();
        AssertIgnored(string.Empty, string.Empty, string.Empty);
        Assert.IsFalse(workspace.Undo.UndoPossible);

        workspace.Undo.Redo();
        AssertIgnored(string.Empty, "A.One: a platform moves here", "A.Two: a platform moves here");

        void AssertIgnored(params string[] expected) => CollectionAssert.AreEqual(expected, Read(workspace, other));
    }

    [TestMethod]
    public void ANoteIsChangedWhereItsMessageIsIgnored_AndStopIgnoringTakesItFromBothPlaces()
    {
        using Workspace workspace = CreateWorkspace(out Room other);
        var edits = workspace.Get<IgnoredFindingEdits>();
        LevelFinding here = Finding("A.One", workspace.Room);
        LevelFinding there = Finding("A.One", other);

        edits.Ignore([here], inRoom: true, "room");
        edits.Ignore([there], inRoom: false, "level");
        AssertIgnored("A.One: level", "A.One: room", string.Empty);

        edits.SetNote([here], "new");
        AssertIgnored("A.One: level", "A.One: new", string.Empty);

        edits.SetNote([there], string.Empty);
        AssertIgnored("A.One: ", "A.One: new", string.Empty);

        edits.StopIgnoring([here]);
        AssertIgnored(string.Empty, string.Empty, string.Empty);

        workspace.Undo.Undo();
        AssertIgnored("A.One: ", "A.One: new", string.Empty);
        workspace.Undo.Undo();
        workspace.Undo.Undo();
        AssertIgnored("A.One: level", "A.One: room", string.Empty);

        void AssertIgnored(params string[] expected) => CollectionAssert.AreEqual(expected, Read(workspace, other));
    }

    [TestMethod]
    public void AProblemOfSeveralRoomsIsIgnoredInAllOfThem()
    {
        using Workspace workspace = CreateWorkspace(out Room other);
        var edits = workspace.Get<IgnoredFindingEdits>();
        LevelFinding finding = Finding("A.One", workspace.Room) with { OtherRooms = [other] };

        edits.Ignore([finding], inRoom: true, "both");
        AssertIgnored(string.Empty, "A.One: both", "A.One: both");

        edits.SetNote([finding], "new");
        AssertIgnored(string.Empty, "A.One: new", "A.One: new");

        edits.StopIgnoring([finding]);
        AssertIgnored(string.Empty, string.Empty, string.Empty);

        workspace.Level.Rooms[Array.IndexOf(workspace.Level.Rooms, other)] = null;
        Assert.IsFalse(edits.CanIgnore(finding, inRoom: true), "One of its rooms is gone.");

        void AssertIgnored(params string[] expected) => CollectionAssert.AreEqual(expected, Read(workspace, other));
    }

    [TestMethod]
    public void AProblemThatReachesAnotherRoom_IsIgnoredAgainWithItsNote()
    {
        using Workspace workspace = CreateWorkspace(out Room other);
        var edits = workspace.Get<IgnoredFindingEdits>();
        LevelFinding one = Finding("A.One", workspace.Room);
        LevelFinding both = one with { OtherRooms = [other] };

        edits.Ignore([one], inRoom: true, "on purpose");

        Assert.AreEqual("on purpose", edits.FindNoteInRooms([both]));

        edits.Ignore([both], inRoom: true, string.Empty);

        Assert.AreEqual("on purpose", workspace.Room.IgnoredFindings["A.One"]);
        Assert.AreEqual(string.Empty, other.IgnoredFindings["A.One"]);

        workspace.Undo.Undo();
        edits.Ignore([both], inRoom: true, "both on purpose");

        Assert.AreEqual("both on purpose", workspace.Room.IgnoredFindings["A.One"]);
        Assert.AreEqual("both on purpose", other.IgnoredFindings["A.One"]);
    }

    [TestMethod]
    public void ANoteThatTheUserLeftStaysWhole_AndOneThatTheUserEmptiedIsGone()
    {
        using Workspace workspace = CreateWorkspace(out Room other);
        var edits = workspace.Get<IgnoredFindingEdits>();
        LevelFinding both = Finding("A.One", workspace.Room) with { OtherRooms = [other] };
        string longNote = new('x', IgnoredFindings.MaxNoteLength + 50);
        workspace.Room.IgnoredFindings = IgnoredFindings.None.Add("A.One", longNote);

        edits.Ignore([both], inRoom: true, longNote, edits.FindNoteInRooms([both]));

        Assert.AreEqual(longNote, workspace.Room.IgnoredFindings["A.One"]);
        Assert.AreEqual(IgnoredFindings.MaxNoteLength, other.IgnoredFindings["A.One"].Length);

        workspace.Undo.Undo();
        edits.Ignore([both], inRoom: true, string.Empty, edits.FindNoteInRooms([both]));

        Assert.AreEqual(string.Empty, workspace.Room.IgnoredFindings["A.One"]);
        Assert.AreEqual(string.Empty, other.IgnoredFindings["A.One"]);
    }

    [TestMethod]
    public void ANoteIsWrittenWhereTheRoomsAreStillInTheLevel()
    {
        using Workspace workspace = CreateWorkspace(out Room other);
        var edits = workspace.Get<IgnoredFindingEdits>();
        LevelFinding both = Finding("A.One", workspace.Room) with { OtherRooms = [other] };

        edits.Ignore([both], inRoom: true, "old");
        workspace.Level.Rooms[Array.IndexOf(workspace.Level.Rooms, other)] = null;
        edits.SetNote([both], "new");

        Assert.AreEqual("new", workspace.Room.IgnoredFindings["A.One"]);
        Assert.AreEqual("old", other.IgnoredFindings["A.One"]);
    }

    [TestMethod]
    public void AnEditThatChangesNothingLeavesNoStep()
    {
        using Workspace workspace = CreateWorkspace(out _);
        var edits = workspace.Get<IgnoredFindingEdits>();
        var gone = new Room(workspace.Level, 6, 6, System.Numerics.Vector3.One, "Gone");
        string longNote = new('x', IgnoredFindings.MaxNoteLength + 50);
        workspace.Level.Settings.IgnoredFindings = IgnoredFindings.None.Add("A.Long", longNote);

        edits.Ignore([new LevelFinding("check", LevelFindingSeverity.Error, null, null, "A text without an id.", null)], inRoom: false, "note");
        edits.Ignore([Finding("A.One", null), Finding("A.One", gone)], inRoom: true, "note");
        edits.Ignore([Finding("A.Long", null)], inRoom: false, "note");
        edits.SetNote([Finding("A.One", null), Finding("A.Long", null)], longNote);
        edits.StopIgnoring([Finding("A.One", workspace.Room)]);

        Assert.IsFalse(workspace.Undo.UndoPossible);
        Assert.IsFalse(workspace.Document.HasUnsavedChanges);
        Assert.AreEqual(longNote, workspace.Level.Settings.IgnoredFindings["A.Long"], "The long note of a newer version stays whole.");
    }

    [TestMethod]
    public void ANoteThatIsTooLongEndsWithAWholeCharacter()
    {
        using Workspace workspace = CreateWorkspace(out _);
        string note = new string('x', IgnoredFindings.MaxNoteLength - 1) + "\U0001F600";

        workspace.Get<IgnoredFindingEdits>().Ignore([Finding("A.One", null)], inRoom: false, note);

        Assert.AreEqual(note[..^2], workspace.Level.Settings.IgnoredFindings["A.One"]);
    }

    [TestMethod]
    public void TheUndoOfOtherLevelSettingsKeepsWhatIsIgnored()
    {
        using Workspace workspace = CreateWorkspace(out _);
        LevelSettingsSnapshot before = LevelSettingsSnapshot.Capture(workspace.Level, workspace.Level.Settings);
        workspace.Level.Settings.DefaultAmbientLight = System.Numerics.Vector3.One;
        workspace.Level.Settings.IgnoredFindings = IgnoredFindings.None.Add("A.One", "note");
        workspace.Undo.PushLevelSettingsChanged(before);

        workspace.Undo.Undo();

        Assert.AreEqual("note", workspace.Level.Settings.IgnoredFindings["A.One"]);
    }

    private static Workspace CreateWorkspace(out Room other)
    {
        Level level = Level.CreateSimpleLevel(TRVersion.Game.TombEngine);
        other = level.Rooms[1] = new Room(level, 6, 6, System.Numerics.Vector3.One, "Other") { Position = new TombLib.VectorInt3(40, 0, 0) };

        return new Workspace(TestSettings.Create(), level);
    }

    private static LevelFinding Finding(string id, Room? room)
        => new("check", LevelFindingSeverity.Error, room, null, new FindingFormat(id, "Something is wrong."), null);

    // The level, the selected room and the other one.
    private static string[] Read(Workspace workspace, Room other)
        => [.. new[] { workspace.Level.Settings.IgnoredFindings, workspace.Room.IgnoredFindings, other.IgnoredFindings }
            .Select(static ignored => string.Join(", ", ignored.Select(static entry => entry.Key + ": " + entry.Value)))];
}
