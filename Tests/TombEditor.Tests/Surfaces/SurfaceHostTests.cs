using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombEditor.Tests.KeyBindings;
using TombLib.WPF.Services;
using TombLib.Workbench.Wpf.AgentBridge;

namespace TombEditor.Tests.Surfaces;

/// <summary>
/// What the surfaces do through the host: a command that a menu item or a button runs is a run of the host, a rule that dims an item does not stop a key, the toggles of the descriptors say whether they are on,
/// and the commands of the view models and the context menus are runs of the host too.
/// </summary>
[TestClass]
[DoNotParallelize]
public class SurfaceHostTests
{
    [TestMethod]
    public void ARuleThatDimsAnItemDoesNotStopTheHostFromRunningTheCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();

            // The menu item of the save command is dimmed while nothing changed, and so is the item of a sector command with no sectors selected; a key still ran both before.
            MenuItem save = rig.Menu.Single(static entry => entry.Command == "SaveLevel").Item;

            rig.Workspace.Document.MarkSaved();
            SurfaceRig.Pump();

            Assert.IsFalse(rig.Workspace.Document.HasUnsavedChanges, "The level has no unsaved changes.");
            Assert.IsFalse(save.Command.CanExecute(null), "The command of the item says no.");
            Assert.IsTrue(rig.Host.CanRun("SaveLevel"), "A key press asks the host, which does not know the rule of the menu.");
            Assert.IsTrue(rig.Host.CanRun("SmoothFloor"));
            Assert.IsTrue(rig.Host.CanRun("AddSprite"), "A command that the menu hides in this engine still runs from its key.");
        });
    }

    [TestMethod]
    public void TheStatusOfAnAgentIsInTheStatusBar_AndTheMenuRowStaysAsItIs()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var content = (FrameworkElement)rig.Window.Content;
            var status = rig.Provider.GetRequiredService<AgentStatusViewModel>();
            StatusBar bar = LogicalTreeHelper.GetChildren(rig.Window.statusBarView).OfType<StatusBar>().Single();

            content.Measure(new Size(1000.0, 600.0));
            content.Arrange(new Rect(0.0, 0.0, 1000.0, 600.0));
            content.UpdateLayout();

            double menuRowHeight = rig.Window.menuRow.ActualHeight;
            double menuWidth = rig.Window.mainMenu.ActualWidth;

            AgentStatusChecks.FitTheBar(content, bar, 1000.0, status);

            Assert.AreEqual(menuRowHeight, rig.Window.menuRow.ActualHeight, "The menu row does not know about the agent.");
            Assert.AreEqual(menuWidth, rig.Window.mainMenu.ActualWidth);
        });
    }

    [TestMethod]
    public void ALoadedMenuItemFollowsTheNoticesOfItsCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();

            // The items of the main menu load when their menu opens, and a test must not open a menu, so the items of this menu sit on the first level of a window that is shown where no screen is.
            var menu = new Menu();
            var save = new MenuItem();
            var undo = new MenuItem();
            var paste = new MenuItem();

            EditorMenu.SetCommand(save, "SaveLevel");
            EditorMenu.SetCommand(undo, "Undo");
            EditorMenu.SetCommand(paste, "Paste");
            menu.Items.Add(save);
            menu.Items.Add(undo);
            menu.Items.Add(paste);

            Window window = OffscreenWindow.Create(menu);

            try
            {
                SurfaceRig.Pump();

                Assert.IsTrue(save.IsLoaded);
                Assert.IsFalse(save.IsEnabled, "Nothing changed yet.");
                Assert.IsFalse(undo.IsEnabled);
                Assert.IsFalse(paste.IsEnabled);

                rig.Workspace.Document.MarkChanged();
                rig.Clipboard.Objects = true;
                rig.Provider.GetRequiredService<CommandStateRelay>().NotifyClipboardChanged();
                SurfaceRig.Pump();

                Assert.IsTrue(save.IsEnabled, "The notice of the unsaved changes reached the item.");
                Assert.IsTrue(paste.IsEnabled, "The notice of the clipboard reached the item.");
                Assert.IsFalse(undo.IsEnabled);

                rig.Workspace.Document.MarkSaved();
                SurfaceRig.Pump();

                Assert.IsFalse(save.IsEnabled);
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void AnItemThatIsClickedRunsTheInteractiveCommandThroughTheHost()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var completed = new List<string>();

            rig.Host.CommandRunCompleted += (_, e) => completed.Add(e.Request.CommandId + ":" + e.Result.Outcome);

            MenuItem item = rig.Menu.Single(static entry => entry.Command == "DrawWhiteTextureLightingOnly").Item;
            bool before = rig.Workspace.Settings.Get(ViewportSettings.ShowLightingWhiteTextureOnly);

            item.Command.Execute(null);
            SurfaceRig.Pump();

            Assert.AreEqual(1, completed.Count);
            Assert.AreEqual("DrawWhiteTextureLightingOnly:Completed", completed[0]);
            Assert.AreNotEqual(before, rig.Workspace.Settings.Get(ViewportSettings.ShowLightingWhiteTextureOnly), "The command flipped the flag.");
            Assert.AreEqual(!before, item.IsChecked, "The check mark follows the flag by the notice of the configuration change.");
        });
    }

    [TestMethod]
    public void AToggleOfTheMenuThatIsInvokedRunsItsCommandAndKeepsTheRightMark()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var menu = new Menu();
            var lighting = new MenuItem();
            var geometry = new MenuItem();

            EditorMenu.SetCommand(lighting, "DrawWhiteTextureLightingOnly");
            EditorMenu.SetCommand(geometry, "SwitchGeometryMode");
            menu.Items.Add(lighting);
            menu.Items.Add(geometry);

            Window window = OffscreenWindow.Create(menu);

            try
            {
                SurfaceRig.Pump();

                bool before = rig.Workspace.Settings.Get(ViewportSettings.ShowLightingWhiteTextureOnly);

                Assert.AreEqual(before, lighting.IsChecked);
                Assert.IsTrue(geometry.IsChecked, "The editor starts in the geometry mode.");

                // A toggle that changes: the click flips the item, the command flips the flag, and the mark follows the flag.
                SurfaceTriggerTests.Invoke(lighting);
                SurfaceRig.Pump();

                Assert.AreEqual(!before, rig.Workspace.Settings.Get(ViewportSettings.ShowLightingWhiteTextureOnly), "The command ran.");
                Assert.AreEqual(!before, lighting.IsChecked);

                // A toggle that changes nothing: the click flips the item and the mode stays, so no event says so, and the mark must come back.
                SurfaceTriggerTests.Invoke(geometry);
                SurfaceRig.Pump();

                Assert.AreEqual(EditorMode.Geometry, rig.Workspace.Modes.Mode);
                Assert.IsTrue(geometry.IsChecked, "The item of the mode that is active stays checked.");
            }
            finally
            {
                window.Close();
            }
        });
    }

    [TestMethod]
    public void AToggleButtonThatIsClickedRunsItsCommandAndKeepsTheRightMark()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            ToolBar toolbar = rig.Toolbar.ToolBarTray.ToolBars.Single();
            ToggleButton lighting = ToggleOf(toolbar, "DrawWhiteTextureLightingOnly");
            ToggleButton geometry = ToggleOf(toolbar, "SwitchGeometryMode");

            bool before = rig.Workspace.Settings.Get(ViewportSettings.ShowLightingWhiteTextureOnly);

            Assert.AreEqual(before, lighting.IsChecked);
            Assert.IsTrue(geometry.IsChecked);

            Click(lighting);
            SurfaceRig.Pump();

            Assert.AreEqual(!before, rig.Workspace.Settings.Get(ViewportSettings.ShowLightingWhiteTextureOnly), "The command ran.");
            Assert.AreEqual(!before, lighting.IsChecked);

            // A click flips the button before the command runs, and the mode does not change, so no event of the editor puts the mark back.
            Click(geometry);
            SurfaceRig.Pump();

            Assert.AreEqual(EditorMode.Geometry, rig.Workspace.Modes.Mode);
            Assert.IsTrue(geometry.IsChecked, "The button of the active mode stays pressed.");
        });
    }

    private static ToggleButton ToggleOf(ToolBar toolbar, string commandId)
        => toolbar.Items.OfType<ToggleButton>().First(button => button.Command is SurfaceCommand command && command.CommandId == commandId);

    // What a click of the mouse does to a button: OnClick flips a toggle, raises Click and runs the command.
    private static void Click(ButtonBase button)
    {
        MethodInfo onClick = typeof(ButtonBase).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new AssertFailedException("ButtonBase has no OnClick; the test has to follow WPF.");

        onClick.Invoke(button, null);
    }

    [TestMethod]
    public void TheTogglesOfTheCatalogSayWhetherTheyAreOn()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();

            Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor("DrawPortals", out CommandDescriptor? portals));
            Assert.IsTrue(portals.IsCheckable);

            bool before = portals.IsChecked();

            _ = rig.Workspace.Settings.SetAsync(ViewportSettings.ShowPortals, !before).Result;

            Assert.AreEqual(!before, portals.IsChecked());

            Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor("SwitchGeometryMode", out CommandDescriptor? geometry));
            Assert.IsTrue(geometry.IsChecked());

            Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor("Undo", out CommandDescriptor? undo));
            Assert.IsFalse(undo.IsCheckable, "A command that is no toggle has no mark.");
        });
    }

    [TestMethod]
    public void TheCommandOfAViewModelRunsThroughTheHost_AndWithoutAHostItRunsTheInteractiveCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var completed = new List<string>();

            rig.Host.CommandRunCompleted += (_, e) => completed.Add(e.Request.CommandId);

            ICommand command = HostedCommands.GetCommand("SwitchLightingMode", rig.Workspace.Get<ILevelSessionHost>());

            command.Execute(null);

            CollectionAssert.AreEqual(new[] { "SwitchLightingMode" }, completed);

            // A view that is built where no container exists (a test of a view model) gets the interactive command, with the editor that it names.
            IServiceProvider? previous = ServiceLocator.Current;

            try
            {
                (typeof(ServiceLocator).GetProperty(nameof(ServiceLocator.Current)) ?? throw new InvalidOperationException("The service locator has no Current property.")).SetValue(null, null);
                completed.Clear();
                rig.Workspace.Modes.SwitchMode(EditorMode.Map2D);

                HostedCommands.GetCommand("SwitchGeometryMode", rig.Workspace.Get<ILevelSessionHost>()).Execute(null);

                Assert.AreEqual(0, completed.Count, "The host did not run it.");
                Assert.AreEqual(EditorMode.Geometry, rig.Workspace.Modes.Mode, "The interactive command ran.");
            }
            finally
            {
                if (previous is not null)
                    ServiceLocator.Configure(previous);
            }
        });
    }
}
