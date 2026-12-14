using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Composition;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.KeyBindings;
using TombLib.WPF.Services;
using TombLib.Workbench.Commands;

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

            rig.Editor.HasUnsavedChanges = false;
            SurfaceRig.Pump();

            Assert.IsFalse(rig.Editor.HasUnsavedChanges, "The level has no unsaved changes.");
            Assert.IsFalse(save.Command.CanExecute(null), "The command of the item says no.");
            Assert.IsTrue(rig.Host.CanRun("SaveLevel"), "A key press asks the host, which does not know the rule of the menu.");
            Assert.IsTrue(rig.Host.CanRun("SmoothFloor"));
            Assert.IsTrue(rig.Host.CanRun("AddSprite"), "A command that the menu hides in this engine still runs from its key.");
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

                rig.Editor.HasUnsavedChanges = true;
                rig.Clipboard.Objects = true;
                rig.Provider.GetRequiredService<CommandStateRelay>().NotifyClipboardChanged();
                SurfaceRig.Pump();

                Assert.IsTrue(save.IsEnabled, "The notice of the unsaved changes reached the item.");
                Assert.IsTrue(paste.IsEnabled, "The notice of the clipboard reached the item.");
                Assert.IsFalse(undo.IsEnabled);

                rig.Editor.HasUnsavedChanges = false;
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
    public void AnItemThatIsClickedRunsTheLegacyCommandThroughTheHost()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var completed = new List<string>();

            rig.Host.CommandRunCompleted += (_, e) => completed.Add(e.Request.CommandId + ":" + e.Result.Outcome);

            MenuItem item = rig.Menu.Single(static entry => entry.Command == "DrawWhiteTextureLightingOnly").Item;
            bool before = rig.Editor.Configuration.Rendering3D_ShowLightingWhiteTextureOnly;

            item.Command.Execute(null);
            SurfaceRig.Pump();

            Assert.AreEqual(1, completed.Count);
            Assert.AreEqual("DrawWhiteTextureLightingOnly:Completed", completed[0]);
            Assert.AreNotEqual(before, rig.Editor.Configuration.Rendering3D_ShowLightingWhiteTextureOnly, "The command flipped the flag.");
            Assert.AreEqual(!before, item.IsChecked, "The check mark follows the flag by the notice of the configuration change.");
        });
    }

    [TestMethod]
    public void AToggleThatIsClickedButChangesNothingKeepsTheRightMark()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var toolbar = rig.Toolbar.ToolBarTray.ToolBars.Single();
            ToggleButton geometry = toolbar.Items.OfType<ToggleButton>().First(static button => button.Command is SurfaceCommand { CommandId: "SwitchGeometryMode" });

            Assert.IsTrue(geometry.IsChecked);

            // A click flips the button before the command runs, and the mode does not change, so no event of the editor puts the mark back.
            geometry.IsChecked = false;
            geometry.RaiseEvent(new System.Windows.RoutedEventArgs(ButtonBase.ClickEvent, geometry));
            SurfaceRig.Pump();

            Assert.IsTrue(geometry.IsChecked, "The button of the active mode stays pressed.");
        });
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

            rig.Editor.Configuration.Rendering3D_ShowPortals = !before;

            Assert.AreEqual(!before, portals.IsChecked());

            Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor("SwitchGeometryMode", out CommandDescriptor? geometry));
            Assert.IsTrue(geometry.IsChecked());

            Assert.IsTrue(rig.Host.Catalog.TryGetDescriptor("Undo", out CommandDescriptor? undo));
            Assert.IsFalse(undo.IsCheckable, "A command that is no toggle has no mark.");
        });
    }

    [TestMethod]
    public void TheCommandOfAViewModelRunsThroughTheHost_AndWithoutAHostItRunsTheLegacyCommand()
    {
        StaUiThread.Run(() =>
        {
            using var rig = SurfaceRig.Create();
            var completed = new List<string>();

            rig.Host.CommandRunCompleted += (_, e) => completed.Add(e.Request.CommandId);

            ICommand command = HostedCommands.GetCommand("SwitchLightingMode", rig.Editor);

            command.Execute(null);

            CollectionAssert.AreEqual(new[] { "SwitchLightingMode" }, completed);

            // A view that is built where no container exists (a test of a view model) gets the legacy command, with the editor that it names.
            IServiceProvider? previous = ServiceLocator.Current;

            try
            {
                typeof(ServiceLocator).GetProperty(nameof(ServiceLocator.Current))!.SetValue(null, null);
                completed.Clear();
                rig.Editor.Mode = EditorMode.Map2D;

                HostedCommands.GetCommand("SwitchGeometryMode", rig.Editor).Execute(null);

                Assert.AreEqual(0, completed.Count, "The host did not run it.");
                Assert.AreEqual(EditorMode.Geometry, rig.Editor.Mode, "The legacy command ran.");
            }
            finally
            {
                ServiceLocator.Configure(previous!);
            }
        });
    }
}
