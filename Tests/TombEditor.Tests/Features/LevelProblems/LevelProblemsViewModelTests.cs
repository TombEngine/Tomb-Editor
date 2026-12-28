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

        workspace.Get<ILevelProblemList>().Check();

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
        workspace.Get<ILevelProblemList>().Check();
        IReadOnlyList<LevelProblemRow> rows = panel.Rows;
        panel.SelectedRow = rows[0];

        Assert.IsFalse(panel.IsOutdated);

        workspace.Document.AnnounceRoomGeometryChange(workspace.Room);

        Assert.IsTrue(panel.IsOutdated);
        Assert.AreSame(rows, panel.Rows);
        Assert.AreSame(rows[0], panel.SelectedRow);

        workspace.Get<ILevelProblemList>().Check();

        Assert.IsFalse(panel.IsOutdated);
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
    public void TheStatusBarCountsAfterACheck_OpensThePanel_AndForgetsWithAnotherLevel() => WithWorkspace(static workspace =>
    {
        var list = new StubProblems(workspace, null);
        var shell = new Mock<IShellCommands>();
        var bar = workspace.MakePanel<StatusBarViewModel>(list, shell.Object);
        bar.ShowStepHints(ServiceLocator.ResolveService<ILocalizationService>());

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
        => new(check, severity, null, null, "Something is wrong.", "Do it again.");

    private static void WithWorkspace(Action<Workspace> body)
    {
        using var services = new DialogServiceScope();
        using var workspace = new Workspace(TestSettings.Quiet(), Level.CreateSimpleLevel(TRVersion.Game.TR4));

        body(workspace);
    }

    private sealed class StubProblems(Workspace workspace, IReadOnlyList<LevelFinding>? findings) : ILevelProblemList, ICurrent<ILevelProblemList>
    {
        public IReadOnlyList<ILevelCheck> Checks { get; } = [new StubCheck("many"), new StubCheck("few")];

        public IReadOnlyList<LevelFinding>? Findings { get; set; } = findings;

        public bool IsOutdated { get; set; }

        public ILevelProblemList Value => this;

        public void Check(Action<ILevelCheck>? starting = null, CancellationToken cancellation = default)
        { }

        public void Announce()
            => workspace.Get<IMessenger>().Send(new LevelProblemsChangedMessage());
    }

    private sealed class StubCheck(string id) : ILevelCheck
    {
        public string Id => id;

        public FindingText Name => "Name of " + id;

        public FindingText Description => "Looks for " + id;

        public IEnumerable<LevelFinding> Run(Level level)
            => [];
    }
}
