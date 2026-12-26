using AvalonDock.Layout;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Picks;
using TombEditor.Sessions;
using TombEditor.Tests.KeyBindings;
using TombEditor.Viewport;
using TombLib.Rendering;

namespace TombEditor.Tests.Surfaces;

/// <summary>
/// The paths to the state of an item that the walk of the parity test does not take: a notice from another thread, a click on an item that is dimmed, and a panel that is closed with its own button.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SurfaceTriggerTests
{
    [TestMethod]
    public void ANoticeFromAnotherThreadReachesTheItemsOnTheUserInterfaceThread()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var notices = new List<(string? Id, int Thread)>();

            rig.Host.Runner.CommandStateChanged += (_, e) => notices.Add((e.CommandId, Environment.CurrentManagedThreadId));

            // What the construction of the window left to flush is not the subject.
            SurfaceRig.Pump();
            notices.Clear();

            int uiThread = Environment.CurrentManagedThreadId;
            var relay = rig.Provider.GetRequiredService<CommandStateRelay>();

            UiPump.Await(Task.Run(() => relay.Notify(["Paste", "Paste"])));
            UiPump.WaitUntil(() => notices.Count > 0, "the notice of the pool thread");
            SurfaceRig.Pump();

            Assert.AreEqual(1, notices.Count, "One notice for one id, though it was named twice: " + string.Join(", ", notices.Select(static notice => notice.Id)));
            Assert.AreEqual("Paste", notices[0].Id);
            Assert.AreEqual(uiThread, notices[0].Thread, "The notice is raised on the thread of the dispatcher.");
        });
    }

    [TestMethod]
    public void TheButtonOfTheFlyModeIsPressedWhileTheCameraFlies_AlsoWhenTheViewEndsTheFlight()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();

            ToggleButton button = rig.Toolbar.ToolBarTray.ToolBars.Single().Items.OfType<ToggleButton>()
                .Single(static item => EditorToolButton.GetCommand(item) == "ToggleFlyMode");

            MenuItem menuItem = rig.Menu.Single(static entry => entry.Command == "ToggleFlyMode").Item;
            var viewport = rig.Provider.GetRequiredService<IViewportService>();

            SurfaceRig.Pump();
            Assert.IsFalse(button.IsChecked);
            Assert.IsFalse(menuItem.IsChecked);

            // The 3D view reports both, whether a command, the Escape key or the loss of the focus was the reason.
            viewport.SetFlyMode(true);
            SurfaceRig.Pump();
            Assert.IsTrue(button.IsChecked);
            Assert.IsTrue(menuItem.IsChecked);

            viewport.SetFlyMode(false);
            SurfaceRig.Pump();
            Assert.IsFalse(button.IsChecked);
            Assert.IsFalse(menuItem.IsChecked);
        });
    }

    [TestMethod]
    public void AClickOnAnItemWhoseRuleChangedWithoutANoticeDoesNotRunTheCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var menu = new Menu();
            var select = new MenuItem();

            // A command that only reads and selects, so that a run needs nothing of the user: the item selects the bookmarked object, and it is enabled while there is one.
            EditorMenu.SetCommand(select, "SelectBookmarkedObject");
            menu.Items.Add(select);

            rig.Editor.BookmarkedObject = rig.Handles.Door;

            Window window = OffscreenWindow.Create(menu);

            try
            {
                SurfaceRig.Pump();

                Assert.IsTrue(select.IsEnabled);

                var completed = new List<string>();

                rig.Host.CommandRunCompleted += (_, e) => completed.Add(e.Request.CommandId);

                // The positive control: with the rule met, the invoke of the automation peer reaches the command.
                Invoke(select);
                SurfaceRig.Pump();

                CollectionAssert.AreEqual(new[] { "SelectBookmarkedObject" }, completed, "The invoke runs the command while it is enabled, so the test below can tell a refusal.");

                // The bookmark goes away behind the back of the editor events: the editor stops listening to the changes of the bookmark, and the pick service of the level drops it. No
                // notice comes, so the item still looks enabled, and WPF asks the command again at the click.
                LevelSession session = rig.Provider.GetRequiredService<ILevelSessionHost>().Current ?? throw new InvalidOperationException("The editor has no level.");

                rig.Provider.GetRequiredService<IMessenger>().Unregister<BookmarkChangedMessage>(rig.Editor);
                session.Services.GetRequiredService<IPickService>().SetBookmark(null);
                completed.Clear();

                Assert.IsTrue(select.IsEnabled, "No notice came, so the item is stale.");

                Invoke(select);
                SurfaceRig.Pump();

                Assert.AreEqual(0, completed.Count, "The dimmed command did not run.");
            }
            finally
            {
                window.Close();
            }
        });
    }

    // The click that the automation of WPF makes: it flips a checkable item, raises Click and runs the command, like a click of the mouse.
    internal static void Invoke(MenuItem item)
    {
        var provider = new MenuItemAutomationPeer(item).GetPattern(PatternInterface.Invoke) as IInvokeProvider
            ?? throw new AssertFailedException("The automation peer of the item offers no invoke.");

        provider.Invoke();
    }

    [TestMethod]
    public void APanelThatIsClosedWithItsOwnButtonIsUncheckedWhenTheWindowMenuOpens()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            MenuItem item = rig.Menu.Single(static entry => entry.Command == "ShowRoomOptions").Item;
            LayoutAnchorable panel = rig.Window.dockManager.Layout.Descendents().OfType<LayoutAnchorable>().First(static anchorable => anchorable.ContentId == "roomOptions");

            SurfaceRig.Pump();

            Assert.IsTrue(item.IsChecked, "The room options panel is part of the default layout.");

            // The button of the panel raises no event of the editor.
            panel.Hide();
            SurfaceRig.Pump();

            MenuItem windowMenu = rig.Window.mainMenu.Items.OfType<MenuItem>().Single(static top => top.Header as string == "Window");

            windowMenu.RaiseEvent(new RoutedEventArgs(MenuItem.SubmenuOpenedEvent, windowMenu));
            SurfaceRig.Pump();

            Assert.IsFalse(item.IsChecked);
        });
    }

    [TestMethod]
    public void TheFollowersOfTheButtonsOfARebuiltToolbarAreDroppedAtTheNextNotice()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();

            int baseline = Subscribers(rig.Host.Runner);

            RebuildTheToolbar(rig, 3);

            Assert.IsTrue(Subscribers(rig.Host.Runner) > baseline, "Each rebuild gave the new buttons their followers.");

            // The old buttons are only held weakly, by their followers and by the event manager of WPF.
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            rig.Host.RaiseCommandStateChanged();

            Assert.AreEqual(baseline, Subscribers(rig.Host.Runner), "A follower whose button is gone leaves at the next notice, so only the followers of the current toolbar remain.");
        });
    }

    // Its own method, so that no local of the test keeps an old toolbar alive.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RebuildTheToolbar(SurfaceRig rig, int times)
    {
        for (int i = 0; i < times; i++)
            rig.Toolbar.BuildToolbar();
    }

    // The number of subscribers of the notices of the runner, which the followers and the commands of the items are.
    private static int Subscribers(Nickelony.Toolkit.Commands.CommandRunner runner)
    {
        FieldInfo field = typeof(Nickelony.Toolkit.Commands.CommandRunner).GetField(nameof(Nickelony.Toolkit.Commands.CommandRunner.CommandStateChanged), BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new AssertFailedException("The runner keeps its subscribers in no field that is named like the event; the test has to follow the Toolkit.");

        return (field.GetValue(runner) as Delegate)?.GetInvocationList().Length ?? 0;
    }
}
