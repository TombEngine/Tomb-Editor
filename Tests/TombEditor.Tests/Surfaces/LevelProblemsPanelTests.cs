using AvalonDock.Layout;
using System.Reflection;
using System.Xml.Linq;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Features.LevelProblems;
using TombEditor.LevelProblems;
using TombEditor.Sessions;
using TombEditor.Tests.Composition;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.KeyBindings;
using TombLib.LevelData.Analysis.Checks;

namespace TombEditor.Tests.Surfaces;

/// <summary>The panel of the level problems in the main window: the check command brings the panel forward and fills it while the user goes on, also when the layout of the user was saved before the panel existed.</summary>
[TestClass]
[DoNotParallelize]
public sealed class LevelProblemsPanelTests
{
    [TestMethod]
    public void CheckLevelShowsThePanel_OpensNoWindow_AndFillsItWhileTheEditorGoesOn() => StaUiThread.Run(static () =>
    {
        using var rig = SurfaceRig.Create();
        using var shown = new ShownContent(rig.Window, 1600, 1000);
        List<string> windows = [];
        using var answers = new DialogAnswers([], windows.Add);

        LayoutAnchorable panel = Panel(rig.Window)!;
        Assert.AreEqual("contentBrowser, palette, levelProblems", string.Join(", ", panel.Parent!.Children.Cast<LayoutAnchorable>().Select(static tab => tab.ContentId)));
        Assert.IsFalse(panel.IsSelected);
        panel.Hide();

        CommandHandler.GetCommand("CheckLevel").Execute(new CommandArgs(null, rig.Workspace.Get<LevelSession>()));

        var model = (LevelProblemsViewModel)rig.Window.levelProblemsView.DataContext;
        ILevelProblemList problems = rig.Workspace.Get<ILevelProblemList>();

        Assert.IsTrue(panel.IsVisible && panel.IsSelected);

        // The checks of this small level may be over already, because the panel handles messages while it is shown.
        Assert.IsTrue(problems.Running is not null || problems.Findings is not null, "The command started the checks.");

        UiPump.WaitUntil(() => problems.Running is null, "the end of the checks");
        SurfaceRig.Pump();

        Assert.AreEqual(0, windows.Count, string.Join(Environment.NewLine, windows));
        Assert.IsFalse(model.IsChecking);
        Assert.IsTrue(model.Rows.Any(static row => row.Severity == LevelFindingSeverity.Error || row.Severity == LevelFindingSeverity.Warning));
        Assert.AreEqual(string.Empty, model.AgeNote, "The checks do not change the level.");
    });

    [TestMethod]
    public void ALayoutFromBeforeThePanel_GetsItBesideTheContentBrowser() => StaUiThread.Run(static () =>
    {
        using var rig = SurfaceRig.Create();
        using var shown = new ShownContent(rig.Window, 1600, 1000);
        XDocument layout = XDocument.Parse((string)Invoke(rig.Window, "SerializeDockState")!);

        layout.Descendants("LayoutAnchorable").Single(static panel => (string?)panel.Attribute("ContentId") == "levelProblems").Remove();
        Invoke(rig.Window, "LoadDockState", layout.ToString());
        SurfaceRig.Pump();
        Assert.IsNull(Panel(rig.Window));

        Invoke(rig.Window, "ActivateSearch", "LevelProblems");
        SurfaceRig.Pump();

        LayoutAnchorable panel = Panel(rig.Window)!;
        Assert.AreSame(rig.Window.levelProblemsView, panel.Content);
        Assert.IsTrue(panel.IsSelected);
        CollectionAssert.Contains(panel.Parent!.Children.Cast<LayoutAnchorable>().Select(static tab => tab.ContentId).ToArray(), "contentBrowser");
    });

    private static LayoutAnchorable? Panel(MainWindow window)
        => window.dockManager.Layout.Descendents().OfType<LayoutAnchorable>().FirstOrDefault(static panel => panel.ContentId == "levelProblems");

    private static object? Invoke(MainWindow window, string method, params object[] arguments)
        => typeof(MainWindow).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(window, arguments);
}
