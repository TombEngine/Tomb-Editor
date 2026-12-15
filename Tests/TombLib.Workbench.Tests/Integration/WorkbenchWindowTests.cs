using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Palette;
using TombLib.Workbench.Tests.Infrastructure;

namespace TombLib.Workbench.Tests.Integration;

/// <summary>
/// Tests on a window that is composed the way the studio composes the workbench: it shows the emitted menu and toolbar in the DarkUI style, shortcuts work from an
/// editor and from a non-editor control, the palette lists the commands, and <c>TombLib.Workbench</c> builds as <c>net10.0</c> with no
/// WPF reference. <c>Manual_ShowTheWorkbenchWindow</c> shows the same window on screen.
/// </summary>
[TestClass]
public class WorkbenchWindowTests
{
    [TestMethod]
    public void TheWindowShowsTheEmittedMenuAndToolbarInTheDarkUiStyle()
    {
        WpfTestHost.Run(() =>
        {
            using var exit = WorkbenchTestWindow.Create();

            // The emitted controls are the exact types, so the implicit DarkUI styles apply to them.
            Assert.AreSame(Application.Current.FindResource(typeof(Menu)), exit.Menu.Style, "The menu bar takes the DarkUI menu style.");
            Assert.AreSame(Application.Current.FindResource(typeof(ToolBar)), exit.Toolbar.ToolBars[0].Style, "The toolbar takes the DarkUI toolbar style.");

            string[] headers = [.. exit.Menu.Items.OfType<MenuItem>().Select(static item => (string)item.Header)];
            var save = (MenuItem)((MenuItem)exit.Menu.Items[0]).Items[0];
            var buttons = exit.Toolbar.ToolBars[0].Items.OfType<Button>().ToList();

            CollectionAssert.AreEquivalent(new[] { "File", "Build", "Edit" }, headers);
            Assert.AreEqual("F2", save.InputGestureText, "The shortcut text is the one the key bindings give the command.");
            Assert.IsNotNull(save.Icon, "A command with an icon key shows its icon.");
            Assert.AreEqual(2, buttons.Count, "The Main toolbar has the save and build buttons.");
            Assert.IsTrue(buttons.All(static button => button.Content is Image), "The toolbar buttons show icons.");

            // What is on screen: the menu paints the DarkUI background of the palette, not the system menu color.
            exit.Window.UpdateLayout();

            var bitmap = ThemeTestKit.Render(exit.Menu, 300, exit.Menu.ActualHeight, "exit-window");
            var pixels = new byte[4];

            bitmap.CopyPixels(new Int32Rect(290, 2, 1, 1), pixels, 4, 0);

            Assert.AreEqual(ThemeTestKit.Resolve("Brush_Background"), Color.FromRgb(pixels[2], pixels[1], pixels[0]), "The menu bar paints the DarkUI background.");
        });
    }

    [TestMethod]
    public void ShortcutsWorkFromAnEditorAndFromANonEditorControl()
    {
        WpfTestHost.Run(() =>
        {
            using var exit = WorkbenchTestWindow.Create();

            // A global shortcut works from a control that is not an editor, and from the editor.
            exit.Focus(exit.Plain);
            exit.PressKey(exit.Plain, Key.F5);

            Assert.AreEqual(1, exit.RunsOf("build.run"), "A global shortcut works while a text box that is not an editor has the focus.");

            exit.Focus(exit.Editor);
            exit.PressKey(exit.Editor, Key.F5);

            Assert.AreEqual(2, exit.RunsOf("build.run"), "A global shortcut works from the editor too.");

            // An editor shortcut works only in the editor and falls through anywhere else.
            exit.Focus(exit.Plain);
            exit.PressKey(exit.Plain, Key.F6);

            Assert.AreEqual(0, exit.RunsOf("edit.comment"), "A text box beside the editor keeps the key.");

            exit.Focus(exit.Editor);
            exit.PressKey(exit.Editor, Key.F6);

            Assert.AreEqual(1, exit.RunsOf("edit.comment"), "The editor shortcut works in the editor.");

            // A command that cannot run does not consume its key, in the editor either.
            bool handled = exit.PressKey(exit.Editor, Key.F7);

            Assert.AreEqual(0, exit.RunsOf("edit.cut"), "An unavailable command is not run.");
            Assert.IsFalse(handled, "An unavailable command does not consume its key, so the key falls through to the control that has the focus.");
        });
    }

    [TestMethod]
    public void ThePaletteListsTheCommandsOfTheWindowWithTheirShortcuts()
    {
        WpfTestHost.Run(() =>
        {
            using var exit = WorkbenchTestWindow.Create();

            Assert.AreEqual(CommandRunOutcome.Completed, WpfTestHost.Await(exit.Commands.RunAsync(new CommandRunRequest("palette.commands"))).Outcome);
            WpfTestHost.WaitUntil(() => exit.Palette.Controller.State.Rows.Any(static row => row.Item is not null), "the palette to list");
            WpfTestHost.WaitUntil(() => exit.PalettePresenter.IsOpen, "the popup to open");

            var items = exit.Palette.Controller.State.Rows.Where(static row => row.Item is not null).Select(static row => row.Item!).ToDictionary(static item => item.Key);

            CollectionAssert.IsSubsetOf(new[] { "file.save", "build.run", "edit.comment", "edit.cut", "palette.commands", "palette.modes" }, items.Keys.ToArray(), "The palette lists what the menu and the keys run.");
            Assert.AreEqual("F2", items["file.save"].TrailingText);
            Assert.AreEqual("Ctrl+Shift+P", items["palette.commands"].TrailingText);
            Assert.IsFalse(items["edit.cut"].IsEnabled, "A command that cannot run is listed dimmed.");
            Assert.IsFalse(items["palette.files"].IsEnabled, "A mode that no provider serves is listed dimmed, with the reason.");
        });
    }

    [TestMethod]
    public void ARebindingReachesTheMenuThePaletteAndTheKeys()
    {
        WpfTestHost.Run(() =>
        {
            using var exit = WorkbenchTestWindow.Create();

            var save = (MenuItem)((MenuItem)exit.Menu.Items[0]).Items[0];

            Assert.AreEqual(KeyBindingOutcome.Succeeded, WpfTestHost.Await(exit.Keys.Service.ApplyAsync("file.save", [new KeyChord(new KeyStroke(KeyCode.F3, KeyModifiers.None))])));

            WpfTestHost.WaitUntil(() => save.InputGestureText == "F3", "the menu to show the new shortcut");

            exit.Focus(exit.Plain);
            exit.PressKey(exit.Plain, Key.F2);

            Assert.AreEqual(0, exit.RunsOf("file.save"), "The old key no longer runs the command.");

            exit.PressKey(exit.Plain, Key.F3);

            Assert.AreEqual(1, exit.RunsOf("file.save"), "The new key does.");

            exit.Palette.Open(PaletteModes.Commands);
            WpfTestHost.WaitUntil(() => exit.Palette.Controller.State.Rows.Any(static row => row.Item?.Key == "file.save"), "the palette to list");

            Assert.AreEqual("F3", exit.Palette.Controller.State.Rows.First(static row => row.Item?.Key == "file.save").Item!.TrailingText, "The palette shows the key that works.");
        });
    }

    [TestMethod]
    public void TombLibWorkbenchBuildsAsNet10WithNoWpfReference()
    {
        Assembly workbench = typeof(CommandHost).Assembly;
        string[] wpfAndWindows = ["PresentationFramework", "PresentationCore", "WindowsBase", "System.Xaml", "System.Windows.Forms", "System.Windows.Forms.Primitives", "System.Drawing.Common", "UIAutomationTypes", "UIAutomationProvider"];

        string[] references = [.. workbench.GetReferencedAssemblies().Select(static name => name.Name ?? string.Empty)];

        Assert.AreEqual("TombLib.Workbench", workbench.GetName().Name);
        Assert.AreEqual(0, references.Intersect(wpfAndWindows, StringComparer.Ordinal).Count(), "TombLib.Workbench references WPF: " + string.Join(", ", references.Intersect(wpfAndWindows)));
        Assert.AreEqual(".NETCoreApp,Version=v10.0", workbench.GetCustomAttribute<System.Runtime.Versioning.TargetFrameworkAttribute>()?.FrameworkName);
        Assert.IsFalse(workbench.GetCustomAttributesData().Any(static data => data.AttributeType.Name == "TargetPlatformAttribute"), "net10.0, not net10.0-windows.");

        // The project file says the same: no windows suffix, no WPF.
        string project = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "TombLib", "TombLib.Workbench", "TombLib.Workbench.csproj"));

        StringAssert.Contains(project, "<TargetFramework>net10.0</TargetFramework>");
        Assert.IsFalse(project.Contains("UseWPF", StringComparison.Ordinal));
        Assert.IsFalse(project.Contains("net10.0-windows", StringComparison.Ordinal));
    }

    // A person runs this to look at the window on screen and try the keys: set TOMB_WORKBENCH_HARNESS=1 and filter on Manual.
    [TestMethod]
    [TestCategory("Manual")]
    public void Manual_ShowTheWorkbenchWindow()
    {
        if (Environment.GetEnvironmentVariable("TOMB_WORKBENCH_HARNESS") != "1")
            Assert.Inconclusive("Manual harness: set TOMB_WORKBENCH_HARNESS=1 to show the exit window until it is closed.");

        WpfTestHost.Run(() =>
        {
            using var exit = WorkbenchTestWindow.Create(onScreen: true);
            bool closed = false;

            exit.Window.Closed += (_, _) => closed = true;
            exit.Window.Title = "Workbench exit window: F2 save, F5 build, F6 comments in the first box only, Ctrl+Shift+P palette";

            WpfTestHost.WaitUntil(() => closed, "the window to be closed", timeoutMilliseconds: 600000);
        });
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Tomb Editor.sln")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new DirectoryNotFoundException("Tomb Editor.sln was not found above " + AppContext.BaseDirectory);
    }
}
