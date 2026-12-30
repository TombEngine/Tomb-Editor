using CommunityToolkit.Mvvm.Messaging;
using Moq;
using TombEditor.Commands;
using TombEditor.Documents;
using TombEditor.Features.LevelProblems;
using TombEditor.Features.StatusBar;
using TombEditor.LevelProblems;
using TombEditor.Notifications;
using TombEditor.Rooms;
using TombEditor.Sessions;
using TombEditor.Shell;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.Analysis.Checks;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Tests.Features.LevelProblems;

/// <summary>
/// The panel of the level problems and their numbers in the status bar: they follow the list of the open level, filter and limit its rows, say when the level was changed since, and survive a problem whose room is gone.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LevelProblemsViewModelTests
{
    [TestMethod]
    public void TheProblemsOfACheckBecomeRows_TheWorstFirst_AndAnotherLevelEmptiesTheList() => WithWorkspace(static workspace =>
    {
        var panel = workspace.MakePanel<LevelProblemsViewModel>();

        Assert.AreEqual(0, panel.Rows.Count);
        StringAssert.Contains(panel.EmptyText, "not checked");

        workspace.CheckLevel();

        LevelProblemRow lara = panel.Rows.Single(static row => row.Finding?.Check == LaraCheck.CheckId);
        Assert.IsTrue(lara.Message.Length > 0 && lara.CheckName.Length > 0 && lara.SeverityName.Length > 0);
        Assert.AreEqual(string.Empty, panel.EmptyText);
        CollectionAssert.AreEqual(panel.Rows.OrderBy(static row => row.Severity).ToArray(), panel.Rows.ToArray());
        Assert.AreEqual(panel.Rows.Count, panel.ErrorCount + panel.WarningCount + panel.InformationCount);

        panel.SelectedRow = lara;
        workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TR4));

        Assert.AreEqual(0, panel.Rows.Count);
        Assert.AreEqual(1, panel.Checks.Count);
        Assert.IsNull(panel.SelectedRow);
        Assert.IsNull(lara.Finding, "A grid can keep a row that was clicked, and the row would keep the level.");
        StringAssert.Contains(panel.EmptyText, "not checked");
        panel.Cleanup();
    });

    [TestMethod]
    public void AChangeOfTheLevelMarksTheListAndKeepsItsRowsAndTheSelection() => WithWorkspace(static workspace =>
    {
        var panel = workspace.MakePanel<LevelProblemsViewModel>();
        workspace.CheckLevel();
        IReadOnlyList<LevelProblemRow> rows = panel.Rows;
        panel.SelectedRow = rows[0];

        Assert.AreEqual(string.Empty, panel.AgeNote);

        workspace.Document.AnnounceRoomGeometryChange(workspace.Room);

        StringAssert.Contains(panel.AgeNote, "changed after this check");
        Assert.AreSame(rows, panel.Rows);
        Assert.AreSame(rows[0], panel.SelectedRow);

        workspace.CheckLevel();

        Assert.AreEqual(string.Empty, panel.AgeNote);
        panel.Cleanup();
    });

    [TestMethod]
    public void ACheckWithManyProblemsIsShortened_UntilItIsChosen() => WithWorkspace(static workspace =>
    {
        const int Many = LevelProblemsViewModel.MaxRowsPerCheck + 5;
        var list = new StubProblems(workspace, [.. Enumerable.Range(0, Many).Select(static _ => Finding("many", LevelFindingSeverity.Information)), Finding("few", LevelFindingSeverity.Error)]);
        var panel = workspace.MakePanel<LevelProblemsViewModel>(list);
        list.Announce();

        Assert.AreEqual(LevelProblemsViewModel.MaxRowsPerCheck + 1, panel.Rows.Count);
        Assert.AreEqual("few", panel.Rows[0].Finding?.Check);
        Assert.AreEqual(Many, panel.InformationCount, "The numbers count every problem.");
        StringAssert.Contains(panel.LimitNote, $"Name of many ({Many})");

        panel.SelectedCheck = panel.Checks.Single(static check => check.Id == "many");

        Assert.AreEqual(Many, panel.Rows.Count);
        Assert.AreEqual(string.Empty, panel.LimitNote);

        // The choice stays over another run.
        list.Findings = [Finding("many", LevelFindingSeverity.Information), Finding("few", LevelFindingSeverity.Error)];
        list.Announce();

        Assert.AreEqual("many", panel.SelectedCheck?.Id);
        Assert.AreEqual(1, panel.Rows.Count);

        // A check without problems leaves the choice.
        list.Findings = [Finding("few", LevelFindingSeverity.Error)];
        list.Announce();

        Assert.IsNull(panel.SelectedCheck?.Id);
        Assert.AreEqual(1, panel.Rows.Count);
        panel.Cleanup();
    });

    [TestMethod]
    public void AProblemOfACheckThatIsNotInTheListOfChecks_HasTheIdAsItsName() => WithWorkspace(static workspace =>
    {
        var list = new StubProblems(workspace, [Finding("unknown", LevelFindingSeverity.Error)]);
        var panel = workspace.MakePanel<LevelProblemsViewModel>(list);
        list.Announce();

        Assert.AreEqual("unknown", panel.Rows.Single().CheckName);
        Assert.AreEqual("unknown (1)", panel.Checks.Single(static check => check.Id == "unknown").Label);
        panel.Cleanup();
    });

    [TestMethod]
    public void TheSeveritiesFilterTheRows_AndTheEmptyListSaysWhy() => WithWorkspace(static workspace =>
    {
        var list = new StubProblems(workspace, [Finding("few", LevelFindingSeverity.Error), Finding("few", LevelFindingSeverity.Warning), Finding("many", LevelFindingSeverity.Information)]);
        var panel = workspace.MakePanel<LevelProblemsViewModel>(list);
        list.Announce();

        panel.ShowWarnings = false;

        CollectionAssert.AreEqual(new[] { LevelFindingSeverity.Error, LevelFindingSeverity.Information }, panel.Rows.Select(static row => row.Severity).ToArray());

        panel.ShowErrors = false;
        panel.ShowInformation = false;

        Assert.AreEqual(0, panel.Rows.Count);
        StringAssert.Contains(panel.EmptyText, "filters");

        list.Findings = [];
        list.Announce();

        StringAssert.Contains(panel.EmptyText, "no problems");
        panel.Cleanup();
    });

    [TestMethod]
    public void ARowGoesToItsPlace_AndOneWhoseRoomIsGoneSaysSo() => WithWorkspace(static workspace =>
    {
        Room first = workspace.Room;
        var other = new Room(workspace.Level, 8, 8, first.Properties.AmbientLight, "Cellar");
        workspace.Level.AssignRoomToFree(other);

        var list = new StubProblems(workspace,
        [
            Finding("few", LevelFindingSeverity.Error) with { Room = other, Sector = new VectorInt2(2, 3) },
            Finding("few", LevelFindingSeverity.Error)
        ]);
        var notifications = new Mock<INotificationService>();
        var panel = workspace.MakePanel<LevelProblemsViewModel>(list, notifications.Object);
        list.Announce();

        Assert.IsFalse(panel.GoToCommand.CanExecute(null));

        LevelProblemRow row = panel.Rows[0];
        StringAssert.Contains(row.Room, "Cellar");
        Assert.AreEqual("2, 3", row.Sector);

        panel.SelectedRow = row;
        panel.GoToCommand.Execute(null);

        Assert.AreSame(other, workspace.Room);
        Assert.AreEqual(new VectorInt2(2, 3), workspace.Selection.Sectors.Start);

        // A problem of the whole level has no place.
        panel.SelectedRow = panel.Rows[1];
        panel.GoToCommand.Execute(null);

        Assert.AreSame(other, workspace.Room);
        notifications.Verify(static service => service.Notify(It.IsAny<string>(), It.IsAny<PopupType>(), It.IsAny<bool>()), Times.Never);

        workspace.Selection.SelectObject(null);
        workspace.Get<TombEditor.Navigation.RoomNavigation>().SelectRoom(first);
        workspace.Level.DeleteRoom(other);
        workspace.Document.AnnounceRoomListChange();
        panel.SelectedRow = row;
        panel.GoToCommand.Execute(null);

        Assert.AreSame(first, workspace.Room);
        notifications.Verify(static service => service.Notify(It.Is<string>(static text => text.Contains("Cellar")), PopupType.Warning, It.IsAny<bool>()), Times.Once);
        panel.Cleanup();
    });

    [TestMethod]
    public void APlaceIsARowBelowItsProblem_AndGoesToItsSector_AndTheNumbersCountProblems() => WithWorkspace(static workspace =>
    {
        var list = new StubProblems(workspace, [AtPlaces("few", workspace.Room, (2, 3), (4, 1)), Finding("few", LevelFindingSeverity.Error)]);
        var panel = workspace.MakePanel<LevelProblemsViewModel>(list);
        list.Announce();

        LevelProblemRow parent = panel.Rows[1];
        Assert.AreEqual(2, panel.Rows.Count, "The rows are collapsed at first.");
        Assert.IsTrue(parent is { HasPlaces: true, IsExpanded: false } && !panel.Rows[0].HasPlaces);

        panel.ToggleExpansionCommand.Execute(parent);

        CollectionAssert.AreEqual(new[] { ": Something is wrong.", "2, 3: Something is wrong.", "2, 3: Part of 2", "4, 1: Part of 4" }, panel.Rows.Select(static row => $"{row.Sector}: {row.Message}").ToArray());
        Assert.AreEqual((1, 1), (panel.ErrorCount, panel.WarningCount));
        Assert.AreEqual("Name of few (2)", panel.Checks[1].Label);

        LevelProblemRow place = panel.Rows[3];
        panel.SelectedRow = place;
        panel.GoToCommand.Execute(null);

        Assert.AreEqual(new VectorInt2(4, 1), workspace.Selection.Sectors.Start);

        // Collapsed by its arrow, the list has the problem selected instead of the row that is gone.
        panel.ToggleExpansionCommand.Execute(parent);

        Assert.AreEqual(2, panel.Rows.Count);
        Assert.AreSame(parent, panel.SelectedRow);
        Assert.IsTrue(place.Finding is null && place.Place is null, "A grid can keep a row that was clicked, and the row would keep the level.");

        panel.GoToCommand.Execute(null);

        Assert.AreEqual(new VectorInt2(2, 3), workspace.Selection.Sectors.Start, "The problem itself goes to its first place.");
        panel.Cleanup();
    });

    [TestMethod]
    public void APlaceInAnotherRoomNamesTheRoom_AndIsSelectedWithAllItsSectors() => WithWorkspace(static workspace =>
    {
        Room first = workspace.Room;
        var other = new Room(workspace.Level, 8, 8, first.Properties.AmbientLight, "Cellar");
        workspace.Level.AssignRoomToFree(other);

        LevelFindingPlace[] places =
        [
            new(new VectorInt2(2, 3), "here") { Room = first, Area = new RectangleInt2(2, 3, 3, 4) },
            new(new VectorInt2(1, 2), "there") { Room = other, Area = new RectangleInt2(1, 2, 4, 2) },
            new(null, "everywhere") { Room = other }
        ];

        var list = new StubProblems(workspace, [Finding("few", LevelFindingSeverity.Error) with { Room = first, Sector = places[0].Sector, Area = places[0].Area, Places = places, OtherRooms = [other] }]);
        var panel = workspace.MakePanel<LevelProblemsViewModel>(list);
        list.Announce();
        panel.ToggleExpansionCommand.Execute(panel.Rows[0]);

        CollectionAssert.AreEqual(new[] { string.Empty, other.ToString(), other.ToString() }, panel.Rows.Skip(1).Select(static row => row.Room).ToArray());
        CollectionAssert.AreEqual(new[] { "2, 3", "1, 2", string.Empty }, panel.Rows.Skip(1).Select(static row => row.Sector).ToArray());

        GoTo(0, first, new RectangleInt2(2, 3, 3, 4));
        GoTo(2, other, new RectangleInt2(1, 2, 4, 2));
        GoTo(1, first, new RectangleInt2(2, 3, 3, 4));
        GoTo(3, other, null);
        panel.Cleanup();

        void GoTo(int row, Room room, RectangleInt2? area)
        {
            panel.SelectedRow = panel.Rows[row];
            panel.GoToCommand.Execute(null);

            Assert.AreSame(room, workspace.Room);

            if (area is { } sectors)
                Assert.AreEqual((sectors.Start, sectors.End), (workspace.Selection.Sectors.Start, workspace.Selection.Sectors.End));
        }
    });

    [TestMethod]
    public void TheArrowKeysMoveThroughTheRowsAsInATree() => WithWorkspace(static workspace =>
    {
        var list = new StubProblems(workspace, [AtPlaces("few", workspace.Room, (2, 3), (4, 1)), Finding("few", LevelFindingSeverity.Warning)]);
        var panel = workspace.MakePanel<LevelProblemsViewModel>(list);
        list.Announce();
        LevelProblemRow parent = panel.Rows[0];

        Assert.IsFalse(panel.ExpandOrDescendCommand.CanExecute(null) || panel.CollapseOrAscendCommand.CanExecute(null));

        panel.SelectedRow = parent;
        panel.ExpandOrDescendCommand.Execute(null);

        Assert.IsTrue(parent.IsExpanded);
        Assert.AreSame(parent, panel.SelectedRow);

        panel.ExpandOrDescendCommand.Execute(null);

        Assert.AreSame(parent.Places[0], panel.SelectedRow);
        Assert.IsFalse(panel.ExpandOrDescendCommand.CanExecute(null));

        panel.CollapseOrAscendCommand.Execute(null);

        Assert.AreSame(parent, panel.SelectedRow);
        Assert.IsTrue(parent.IsExpanded);

        panel.CollapseOrAscendCommand.Execute(null);

        Assert.IsFalse(parent.IsExpanded);
        Assert.AreEqual(2, panel.Rows.Count);

        // A problem with one place has nothing to expand.
        panel.SelectedRow = panel.Rows[1];

        Assert.IsFalse(panel.ExpandOrDescendCommand.CanExecute(null) || panel.CollapseOrAscendCommand.CanExecute(null));
        panel.Cleanup();
    });

    [TestMethod]
    public void WhatIsExpandedStaysSo_OverAFilterAndAnotherCheck_AsLongAsTheProblemOfTheRoomIsThere() => WithWorkspace(static workspace =>
    {
        var other = new Room(workspace.Level, 8, 8, workspace.Room.Properties.AmbientLight, "Cellar");
        workspace.Level.AssignRoomToFree(other);
        var list = new StubProblems(workspace, [AtPlaces("few", workspace.Room, (2, 3), (4, 1)), AtPlaces("few", other, (1, 1), (1, 2))]);
        var panel = workspace.MakePanel<LevelProblemsViewModel>(list);
        list.Announce();
        panel.ToggleExpansionCommand.Execute(panel.Rows[1]);

        panel.ShowWarnings = false;
        Assert.AreEqual(0, panel.Rows.Count, "The places follow the filter of their problem.");
        panel.ShowWarnings = true;
        AssertExpanded(false, true);

        // One place was repaired, and another was added.
        list.Findings = [AtPlaces("few", workspace.Room, (2, 3), (4, 1)), AtPlaces("few", other, (1, 2), (3, 3), (3, 4))];
        list.Announce();
        AssertExpanded(false, true);
        Assert.AreEqual(5, panel.Rows.Count);

        list.Findings = [AtPlaces("few", workspace.Room, (2, 3), (4, 1))];
        list.Announce();
        AssertExpanded(false);

        list.Findings = [AtPlaces("few", other, (1, 2), (3, 3))];
        list.Announce();
        AssertExpanded(false);
        panel.Cleanup();

        void AssertExpanded(params bool[] expected)
            => CollectionAssert.AreEqual(expected, panel.Rows.Where(static row => !row.IsPlace).Select(static row => row.IsExpanded).ToArray());
    });

    [TestMethod]
    public void OfTwoProblemsOfOneKindInARoom_OnlyTheExpandedOneStaysSo() => WithWorkspace(static workspace =>
    {
        foreach (uint id in new uint[] { 100, 100, 101, 101 })
            workspace.Room.AddObject(workspace.Level, new MoveableInstance { WadObjectId = new WadMoveableId(id), Position = new(1536, 0, 1536) });

        var panel = workspace.MakePanel<LevelProblemsViewModel>();
        workspace.CheckLevel();

        panel.ToggleExpansionCommand.Execute(Kinds()[0]);
        AssertExpanded(true, false);

        workspace.CheckLevel();
        AssertExpanded(true, false);

        // The first object of the kind is only its example.
        workspace.Room.RemoveObject(workspace.Level, workspace.Room.Objects.OfType<MoveableInstance>().First(static moveable => moveable.WadObjectId.TypeId == 100));
        workspace.Room.AddObject(workspace.Level, new MoveableInstance { WadObjectId = new WadMoveableId(100), Position = new(2560, 0, 1536) });
        workspace.CheckLevel();
        AssertExpanded(true, false);

        panel.ToggleExpansionCommand.Execute(Kinds()[1]);
        panel.ToggleExpansionCommand.Execute(Kinds()[0]);
        panel.ShowInformation = false;
        AssertExpanded(false, true);
        panel.Cleanup();

        LevelProblemRow[] Kinds()
            => [.. panel.Rows.Where(static row => !row.IsPlace && row.Finding?.Check == MissingObjectCheck.CheckId).OrderBy(static row => ((MoveableInstance)row.Finding!.Object!).WadObjectId.TypeId)];

        void AssertExpanded(params bool[] expected)
            => CollectionAssert.AreEqual(expected, Kinds().Select(static row => row.IsExpanded).ToArray());
    });

    [TestMethod]
    public void OfTwoProblemsThatACheckOfAnExtensionFindsInARoom_OnlyTheExpandedOneStaysSo() => WithWorkspace(static workspace =>
    {
        // The same words at two places, and other words at the first one.
        LevelFinding first = AtPlaces("test.first/doors", workspace.Room, (2, 3), (4, 4)) with { Id = "test.first/doors/no-key" };
        LevelFinding second = AtPlaces("test.first/doors", workspace.Room, (5, 3), (6, 4)) with { Id = "test.first/doors/no-key" };
        var list = new StubProblems(workspace, [first, second, first with { Message = "Something else is wrong." }]);
        var panel = workspace.MakePanel<LevelProblemsViewModel>(list);
        list.Announce();

        panel.ToggleExpansionCommand.Execute(panel.Rows[0]);
        AssertExpanded(true, false, false);

        // A filter makes the rows anew, and so does another check, which finds the same again.
        panel.ShowInformation = false;
        AssertExpanded(true, false, false);

        list.Findings = [.. list.Findings!.Select(static finding => finding with { })];
        list.Announce();
        AssertExpanded(true, false, false);
        panel.Cleanup();

        void AssertExpanded(params bool[] expected)
            => CollectionAssert.AreEqual(expected, panel.Rows.Where(static row => !row.IsPlace).Select(static row => row.IsExpanded).ToArray());
    });

    [TestMethod]
    [DataRow("few")]
    [DataRow("test.first/doors")]
    public void AProblemStaysExpanded_WhenItsFirstPlaceIsCorrectedAndItsWordsChange(string check) => WithWorkspace(workspace =>
    {
        LevelFinding finding = AtPlaces(check, workspace.Room, (2, 3), (4, 4), (5, 5)) with { Id = check + "/no-key" };
        LevelFinding corrected = AtPlaces(check, workspace.Room, (4, 4), (5, 5)) with { Id = check + "/no-key", Message = "2 doors have no key." };
        var list = new StubProblems(workspace, [finding]);
        var panel = workspace.MakePanel<LevelProblemsViewModel>(list);
        list.Announce();
        panel.ToggleExpansionCommand.Execute(panel.Rows[0]);

        list.Findings = [corrected];
        list.Announce();
        Assert.IsTrue(panel.Rows[0].IsExpanded);
        Assert.AreEqual(3, panel.Rows.Count, "The problem and its two places.");

        panel.ToggleExpansionCommand.Execute(panel.Rows[0]);
        list.Findings = [finding];
        list.Announce();
        Assert.IsFalse(panel.Rows[0].IsExpanded, "What the user collapsed stays so.");
        panel.Cleanup();
    });

    [TestMethod]
    public void AnOrderOfTheProblemsKeepsThePlacesBelowThem_AndStaysForTheNextRows() => WithWorkspace(static workspace =>
    {
        var list = new StubProblems(workspace, [AtPlaces("few", workspace.Room, (2, 3), (4, 1)), AtPlaces("many", workspace.Room, (3, 1), (1, 2))]);
        var panel = workspace.MakePanel<LevelProblemsViewModel>(list);
        list.Announce();
        panel.ToggleExpansionCommand.Execute(panel.Rows[0]);
        panel.SelectedRow = panel.Rows[2];
        LevelProblemRow selected = panel.SelectedRow;

        panel.SortBy(nameof(LevelProblemRow.SectorOrder));
        AssertSectors("2, 3", "2, 3", "4, 1", "3, 1");
        Assert.AreSame(selected, panel.SelectedRow);

        panel.SortBy(nameof(LevelProblemRow.SectorOrder));
        AssertSectors("3, 1", "2, 3", "2, 3", "4, 1");

        panel.ShowErrors = false;
        AssertSectors("3, 1", "2, 3", "2, 3", "4, 1");

        // Another column begins with its lowest value.
        panel.SortBy(nameof(LevelProblemRow.CheckName));
        AssertSectors("2, 3", "2, 3", "4, 1", "3, 1");
        Assert.IsFalse(panel.IsSortedDescending);
        panel.Cleanup();

        void AssertSectors(params string[] expected)
            => CollectionAssert.AreEqual(expected, panel.Rows.Select(static row => row.Sector).ToArray());
    });

    [TestMethod]
    public void AnotherLevelForgetsTheRowsOfThePlaces() => WithWorkspace(static workspace =>
    {
        var list = new StubProblems(workspace, [AtPlaces("few", workspace.Room, (2, 3), (4, 1))]);
        var panel = workspace.MakePanel<LevelProblemsViewModel>(list);
        list.Announce();
        panel.ToggleExpansionCommand.Execute(panel.Rows[0]);
        LevelProblemRow[] rows = [.. panel.Rows];

        list.Findings = null;
        workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TR4));

        Assert.AreEqual(0, panel.Rows.Count);
        Assert.IsTrue(rows.All(static row => row is { Finding: null, Place: null, Places.Count: 0 }));
        panel.Cleanup();
    });

    [TestMethod]
    public void AnIgnoredProblemIsLeftOutAndNotCounted_UntilTheIgnoredOnesAreShown() => WithWorkspace(static workspace =>
    {
        LevelFinding noise = StubProblems.WithId("few", "Few.Noise", workspace.Room);
        LevelFinding other = StubProblems.WithId("few", "Few.Other", workspace.Room);
        LevelFinding elsewhere = StubProblems.WithId("many", "Few.Noise");
        var list = new StubProblems(workspace, [noise, other, elsewhere]);
        var panel = workspace.MakePanel<LevelProblemsViewModel>(list);
        var bar = workspace.MakePanel<StatusBarViewModel>(list);
        list.Announce();
        panel.SelectedRow = panel.Rows[0];
        Assert.IsTrue(panel is { IsOtherSelected: true, IsIgnoredSelected: false } && panel.IgnoreInRoomCommand.CanExecute(null) && !panel.StopIgnoringCommand.CanExecute(null));

        workspace.Get<IgnoredFindingEdits>().Ignore([noise], inRoom: true, "a platform moves here");

        AssertRows("Few.Other", "Few.Noise");
        Assert.AreEqual((2, 1), (panel.WarningCount, panel.IgnoredCount));
        Assert.AreEqual(2, bar.WarningCount);
        Assert.AreSame(other, panel.SelectedRow?.Finding, "The next problem takes the place of the one that is gone.");
        Assert.AreEqual("Show ignored (1)", panel.ShowIgnoredText);

        panel.ShowIgnored = true;

        LevelProblemRow row = panel.Rows.Single(static row => row.IsIgnored);
        AssertRows("Few.Other", "Few.Noise", "Few.Noise");
        Assert.AreEqual("a platform moves here", row.Note);
        Assert.AreEqual("Few.Noise\nIgnored in this room. Note: a platform moves here", row.Tip);
        Assert.AreEqual("Something is wrong with Few.Noise. [Few.Noise] Ignored in this room. Note: a platform moves here", row.CopiedText);
        Assert.AreEqual("Name of few (2)", panel.Checks[1].Label, "The numbers of the checks count what is listed.");
        Assert.AreEqual(2, panel.WarningCount);
        Assert.AreSame(other, panel.SelectedRow?.Finding);

        panel.SelectedRow = row;
        Assert.IsTrue(panel is { IsOtherSelected: false, IsIgnoredSelected: true } && panel.EditNoteCommand.CanExecute(null) && !panel.IgnoreInLevelCommand.CanExecute(null));
        panel.StopIgnoringCommand.Execute(null);

        Assert.AreEqual((3, 0), (panel.WarningCount, panel.IgnoredCount));
        Assert.AreSame(noise, panel.SelectedRow?.Finding);
        Assert.AreEqual(3, bar.WarningCount);

        workspace.Undo.Undo();
        Assert.AreEqual((2, 1), (panel.WarningCount, panel.IgnoredCount));

        workspace.Get<IgnoredFindingEdits>().Ignore([other, elsewhere], inRoom: false, string.Empty);
        panel.ShowIgnored = false;
        Assert.AreEqual(0, panel.Rows.Count);
        StringAssert.Contains(panel.EmptyText, "ignored");
        Assert.AreEqual(1, panel.Checks.Count);
        bar.Cleanup();
        panel.Cleanup();

        void AssertRows(params string[] expected) => CollectionAssert.AreEqual(expected, panel.Rows.Select(static row => row.Finding?.Id).ToArray());
    });

    [TestMethod]
    public void TheIgnoredProblemsTakeNoRowFromTheOthers() => WithWorkspace(static workspace =>
    {
        LevelFinding[] ignored = [.. Enumerable.Range(0, LevelProblemsViewModel.MaxRowsPerCheck).Select(static _ => StubProblems.WithId("many", "Many.Noise"))];
        var list = new StubProblems(workspace, [.. ignored, StubProblems.WithId("many", "Many.Other")]);
        var panel = workspace.MakePanel<LevelProblemsViewModel>(list);
        list.Announce();
        workspace.Get<IgnoredFindingEdits>().Ignore([ignored[0]], inRoom: false, string.Empty);
        panel.ShowIgnored = true;

        Assert.AreEqual(LevelProblemsViewModel.MaxRowsPerCheck, panel.Rows.Count);
        Assert.AreEqual("Many.Other", panel.Rows[0].Finding?.Id);
        panel.Cleanup();
    });

    [TestMethod]
    public void SeveralSelectedProblemsAreHandledTogether_ButOnlyTheSameNoteCanBeEdited() => WithWorkspace(static workspace =>
    {
        LevelFinding[] findings = [StubProblems.WithId("few", "Few.One"), StubProblems.WithId("few", "Few.Two"), Finding("few", LevelFindingSeverity.Warning)];
        var list = new StubProblems(workspace, findings);
        var panel = workspace.MakePanel<LevelProblemsViewModel>(list);
        var edits = workspace.Get<IgnoredFindingEdits>();
        list.Announce();
        panel.ShowIgnored = true;

        SelectAll();
        Assert.IsTrue(panel.IgnoreInLevelCommand.CanExecute(null));
        Assert.IsFalse(panel.IgnoreInRoomCommand.CanExecute(null), "None of them is of a room.");

        panel.SelectedRow = panel.Rows[2];
        panel.Select([panel.Rows[2]]);
        Assert.IsFalse(panel.IgnoreInLevelCommand.CanExecute(null), "A text without an id cannot be ignored.");

        edits.Ignore([findings[0]], inRoom: false, "one");
        edits.Ignore([findings[1]], inRoom: false, "two");
        SelectAll();
        Assert.IsTrue(panel is { IsIgnoredSelected: true, IsOtherSelected: true });
        Assert.IsFalse(panel.EditNoteCommand.CanExecute(null));

        edits.SetNote(findings, "same");
        SelectAll();
        Assert.IsTrue(panel.EditNoteCommand.CanExecute(null));

        panel.StopIgnoringCommand.Execute(null);
        Assert.AreEqual(0, panel.IgnoredCount);
        panel.Cleanup();

        void SelectAll()
        {
            panel.SelectedRow = panel.Rows[0];
            panel.Select([.. panel.Rows]);
        }
    });

    [TestMethod]
    public void WhileTheChecksRun_ThePanelTellsWhichOneIsWorking_HowFarItIs_AndForHowLong() => WithWorkspace(static workspace =>
    {
        var list = new StubProblems(workspace, [Finding("few", LevelFindingSeverity.Error)]);
        var panel = workspace.MakePanel<LevelProblemsViewModel>(list);

        Assert.IsFalse(panel.IsChecking);

        list.Running = new LevelCheckState(list.Checks[1], 2, 2, null, TimeSpan.FromSeconds(7.9));
        list.Announce();

        Assert.IsTrue(panel.IsChecking);
        Assert.AreEqual("Checking 2 of 2: Name of few - 0:07", panel.StatusText);
        Assert.AreEqual(1, panel.Rows.Count, "The old list stays.");
        Assert.AreEqual(string.Empty, panel.AgeNote);

        // Nothing is announced for these, so the view asks.
        list.Running = list.Running with { Progress = "34,000 places looked at", Elapsed = TimeSpan.FromSeconds(102) };
        panel.UpdateStatus();
        Assert.AreEqual("Checking 2 of 2: Name of few - 34,000 places looked at - 1:42", panel.StatusText);

        list.Running = list.Running with { Elapsed = new TimeSpan(1, 2, 3) };
        panel.UpdateStatus();
        StringAssert.EndsWith(panel.StatusText, " - 1:02:03");

        panel.StopCheckCommand.Execute(null);
        Assert.AreEqual(1, list.Stops);

        list.Running = null;
        list.LastEnd = LevelCheckEnd.Done;
        list.Announce();
        Assert.IsFalse(panel.IsChecking);
        Assert.AreEqual(string.Empty, panel.AgeNote);
        panel.Cleanup();
    });

    [TestMethod]
    public void AStoppedCheckTellsWhy_AndThatTheListIsAnOldOne() => WithWorkspace(static workspace =>
    {
        var list = new StubProblems(workspace, null);
        var panel = workspace.MakePanel<LevelProblemsViewModel>(list);

        list.LastEnd = LevelCheckEnd.Changed;
        list.Announce();

        Assert.AreEqual("The check was stopped because the level changed.", panel.AgeNote);
        StringAssert.Contains(panel.EmptyText, "not checked");

        list.Findings = [Finding("few", LevelFindingSeverity.Error)];
        list.IsOutdated = true;
        list.Announce();
        Assert.AreEqual("The check was stopped because the level changed. The list is from an earlier check.", panel.AgeNote);

        list.LastEnd = LevelCheckEnd.Stopped;
        list.Announce();
        Assert.AreEqual("You stopped the check. The list is from an earlier check.", panel.AgeNote);

        list.LastEnd = LevelCheckEnd.Done;
        list.IsOutdated = false;
        list.Announce();
        Assert.AreEqual(string.Empty, panel.AgeNote);
        panel.Cleanup();
    });

    [TestMethod]
    public void TheStatusBarCountsAfterACheck_OpensThePanel_AndForgetsWithAnotherLevel() => WithWorkspace(static workspace =>
    {
        var list = new StubProblems(workspace, null);
        var shell = new Mock<IShellCommands>();
        var bar = workspace.MakePanel<StatusBarViewModel>(list, shell.Object);
        bar.Translate(ServiceLocator.ResolveService<ILocalizationService>());

        Assert.IsFalse(bar.HasCheckedLevel);

        list.Findings = [Finding("few", LevelFindingSeverity.Error), Finding("few", LevelFindingSeverity.Error), Finding("few", LevelFindingSeverity.Warning), Finding("many", LevelFindingSeverity.Information)];
        list.Announce();

        Assert.IsTrue(bar.HasCheckedLevel);
        Assert.AreEqual((2, 1), (bar.ErrorCount, bar.WarningCount));
        StringAssert.Contains(bar.ProblemsTooltip, "2 errors, 1 warnings, 1 notes");

        Assert.IsFalse(bar.AreProblemsOutdated);

        list.IsOutdated = true;
        list.Announce();

        Assert.IsTrue(bar.AreProblemsOutdated);
        StringAssert.Contains(bar.ProblemsTooltip, "changed after this check");

        bar.OpenProblemsCommand.Execute(null);
        shell.Verify(static commands => commands.ActivateDefaultControl("LevelProblems"), Times.Once);

        list.Findings = null;
        workspace.Open(Level.CreateSimpleLevel(TRVersion.Game.TR4));

        Assert.IsFalse(bar.HasCheckedLevel);
        bar.Cleanup();
    });

    private static LevelFinding Finding(string check, LevelFindingSeverity severity)
        => StubProblems.Finding(check, severity);

    private static LevelFinding AtPlaces(string check, Room room, params (int X, int Z)[] sectors)
        => StubProblems.AtPlaces(check, room, sectors);

    private static void WithWorkspace(Action<Workspace> body)
    {
        using var services = new DialogServiceScope();
        using var workspace = new Workspace(TestSettings.Quiet(), Level.CreateSimpleLevel(TRVersion.Game.TR4));

        body(workspace);
    }
}
