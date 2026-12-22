using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using TestSupport;
using TombLib.Workbench.Wpf.Commands;
using WadTool.Commands;
using WadTool.Controls;
using WadTool.Services;

namespace WadTool.Tests;

/// <summary>The main window as the container builds it, over a preview panel that needs no rendering device: what its menus and buttons are bound to.</summary>
[TestClass]
[DoNotParallelize]
public class WadToolWindowBindingTests
{
    // The tests do not close the window: closing it ends the application, as the program wants, and the application belongs to every test of the run.
    [TestMethod]
    public void ApplyingPreviewOptionsChangesProjectionWithoutLosingNavigation()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var window = host.Provider.GetRequiredService<MainWindow>();
            var preview = (PanelRenderingMainPreview)((Border)window.FindName("panel3DHost")).Child;
            var camera = preview.Camera;
            camera.MoveCameraLinear(new Vector3(100, 200, 300));
            camera.Rotate(0.25f, 0.1f);
            camera.Zoom(100.0f);
            var position = camera.GetPosition();
            var target = camera.GetTarget();
            var projection = camera.GetViewProjectionMatrix(320, 240);

            host.Session.Configuration.RenderingItem_FieldOfView = 90.0f;
            host.Session.Configuration.RenderingItem_Animate = false;
            ((IWadToolWindow)window).ApplyOptions();

            Assert.AreNotEqual(projection, preview.Camera.GetViewProjectionMatrix(320, 240));
            Assert.AreEqual(MathF.PI / 2.0f, preview.Camera.FieldOfView, 0.0001f);
            Assert.AreEqual(position, preview.Camera.GetPosition());
            Assert.AreEqual(target, preview.Camera.GetTarget());
            Assert.IsFalse(preview.AnimatePreview);
        });
    }

    [TestMethod]
    public void TheStatusBarIsThereOnlyWhileAnAgentIsConnected_WithItsStop_AndTheMenuRowStaysAsItIs()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var window = host.Provider.GetRequiredService<MainWindow>();
            var content = (FrameworkElement)window.Content;
            var bar = LogicalTreeHelper.GetChildren(content).OfType<StatusBar>().Single();
            var menu = LogicalTreeHelper.GetChildren(content).OfType<Menu>().Single();

            window.AgentStatus.IsVisible = false;
            content.Measure(new Size(1000.0, 600.0));
            content.Arrange(new Rect(0.0, 0.0, 1000.0, 600.0));
            content.UpdateLayout();

            double menuHeight = menu.ActualHeight;

            Assert.AreEqual(Visibility.Collapsed, bar.Visibility, "Somebody who uses no agent sees no status bar.");

            AgentStatusChecks.FitTheBar(content, bar, 1000.0, window.AgentStatus);

            Assert.AreEqual(Visibility.Visible, bar.Visibility);
            Assert.AreEqual(menuHeight, menu.ActualHeight, "The menu row does not know about the agent.");
        });
    }

    [TestMethod]
    public void EveryMenuItemAndButtonThatHasACommandIsACommandOfTheHost_AndTheShortcutsAreThereAfterTheKeysAreAttached()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var window = host.Provider.GetRequiredService<MainWindow>();
            var keys = WadToolKeyBindingTests.CreateKeys(host, new WadTreeFocus(static () => null, static () => null));

            host.Provider.GetRequiredService<ShortcutTexts>().Attach(keys);

            var items = Descendants(window).OfType<DependencyObject>().ToList();
            var withCommand = items.Where(static item => item is MenuItem { Command: not null } or Button { Command: not null }).ToList();

            // The agent items belong to the models that every tool of the suite shares: Copy agent setup of the switch and Stop of the status indicator.
            ICommand[] sharedAgentCommands = [window.AgentSwitch.CopySetupCommand, window.AgentStatus.StopCommand];

            Assert.IsTrue(withCommand.Count >= 30, "The menus and the toolbars were found: " + withCommand.Count);
            Assert.IsTrue(withCommand.OfType<MenuItem>().Any(item => ReferenceEquals(item.Command, window.AgentSwitch.CopySetupCommand)), "The Tools menu copies the agent setup.");

            foreach (var item in withCommand)
            {
                var command = item is MenuItem menuItem ? menuItem.Command : ((Button)item).Command;

                if (sharedAgentCommands.Contains(command))
                    continue;

                Assert.IsTrue(command is HostCommand or SelectionActionCommand, item.GetType().Name + " is bound to " + command.GetType().Name + ", not to a command of the host.");
            }

            foreach (var menuItem in items.OfType<MenuItem>().Where(static item => BindingOperations.GetBinding(item, MenuItem.InputGestureTextProperty) is not null))
                Assert.IsFalse(string.IsNullOrWhiteSpace(menuItem.InputGestureText), "The shortcut of " + menuItem.Header + " is empty.");

            var save = items.OfType<MenuItem>().First(static item => item.Command is HostCommand { CommandId: WadToolCommandIds.FileSave });

            Assert.AreEqual("Ctrl+S", save.InputGestureText);
        });
    }

    [TestMethod]
    public void TheEditMenuShowsTheNextStepAndItsShortcut()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            var window = host.Provider.GetRequiredService<MainWindow>();
            var keys = WadToolKeyBindingTests.CreateKeys(host, new WadTreeFocus(static () => null, static () => null));

            host.Provider.GetRequiredService<ShortcutTexts>().Attach(keys);

            var items = Descendants(window).OfType<MenuItem>().ToList();
            var undo = items.First(static item => item.Command is HostCommand { CommandId: "edit.undo" });
            var redo = items.First(static item => item.Command is HostCommand { CommandId: "edit.redo" });

            Assert.AreEqual("Ctrl+Z", undo.InputGestureText);
            Assert.AreEqual("Ctrl+Y / Ctrl+Shift+Z", redo.InputGestureText);
            Assert.AreEqual("Undo", undo.Header);
            Assert.IsFalse(undo.Command.CanExecute(null), "There is nothing to undo yet.");

            host.Wads.Destination = WadFixture.Create();
            WadToolCommandTests.Run(host, WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]));
            Pump();

            Assert.AreEqual("Undo Remove objects", undo.Header, "The menu names the step that the undo takes back.");
            Assert.IsTrue(undo.Command.CanExecute(null));
        });
    }

    // The titles refresh when the dispatcher has had a turn.
    private static void Pump()
        => System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(static () => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);

    [TestMethod]
    public void TheRecentMenuAndTheContextMenusAreBuiltOverCommandsOfTheHost()
    {
        StaUiThread.Run(() =>
        {
            using var host = new WadToolTestHost();
            string recent = System.IO.Path.GetTempFileName();

            try
            {
                // The window lists only the files that exist, so the file stays until the assertions are done.
                host.Session.AddRecentFile(recent);

                var window = host.Provider.GetRequiredService<MainWindow>();
                var menus = Descendants(window).OfType<MenuItem>().Where(static item => item.Name == "openRecentMenu").ToList();

                Assert.AreEqual(1, menus.Count);

                var items = menus[0].Items.OfType<MenuItem>().ToList();

                Assert.IsTrue(items.Count >= 2, "The recent file and the item that clears the list are there.");

                foreach (var item in items)
                    Assert.IsInstanceOfType(item.Command, typeof(HostCommand));
            }
            finally
            {
                System.IO.File.Delete(recent);
            }
        });
    }

    private static IEnumerable<object> Descendants(DependencyObject root)
    {
        yield return root;

        foreach (object child in LogicalTreeHelper.GetChildren(root))
        {
            if (child is DependencyObject element)
            {
                foreach (var descendant in Descendants(element))
                    yield return descendant;
            }
        }
    }
}
