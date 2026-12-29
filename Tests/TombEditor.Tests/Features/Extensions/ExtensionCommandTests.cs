using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.QuickPick;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Features.CommandPalette;
using TombEditor.Features.Dialogs.ToolBarLayout;
using TombEditor.Features.Extensions;
using TombEditor.Settings;
using TombEditor.Tests.KeyBindings;
using TombEditor.Tests.Surfaces;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Extensions;
using PrimaryModifierProfile = Nickelony.Toolkit.KeyBindings.PrimaryModifierProfile;

namespace TombEditor.Tests.Features.Extensions;

/// <summary>
/// The commands of extensions in the editor: the menu Extensions, the command palette, the keys, and a run through the command host.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ExtensionCommandTests
{
    [TestMethod]
    public void WithoutExtensions_TheMenuIsHidden()
        => StaUiThread.Run(static () =>
        {
            using SurfaceRig rig = SurfaceRig.Create();

            Assert.AreEqual(Visibility.Collapsed, rig.Window.extensionsMenu.Visibility);
        });

    [TestMethod]
    public void TheMenuHoldsTheCommandsDirectly_AndInTheSubmenusThatTheyName()
        => StaUiThread.Run(static () =>
        {
            using SurfaceRig rig = Create(
                Extension("A", Command("One"), Command("Two") with { MenuPath = ["Convert"] }, Command("Three") with { MenuPath = ["Convert", "More_less"] }),
                Extension("B", Command("Four"), Command("Five") with { MenuPath = ["convert"] }));

            MenuItem menu = rig.Window.extensionsMenu;

            Assert.AreEqual(Visibility.Visible, menu.Visibility);
            Assert.AreEqual("One; Convert(Two; More__less(Three); Five); Four", Describe(menu));
        });

    [TestMethod]
    public void AnOpenedMenuShowsTheStateOfItsCommands()
        => StaUiThread.Run(static () =>
        {
            string? reason = "Open a level first.";
            bool isOn = false;

            using SurfaceRig rig = Create(Extension("A",
                Command("One") with { Description = "Does one.", Unavailable = () => reason, IsChecked = () => isOn },
                Command("Two") with { Unavailable = static () => throw new InvalidOperationException("No state.") }));

            MenuItem menu = rig.Window.extensionsMenu;
            var one = (MenuItem)menu.Items[0];
            var two = (MenuItem)menu.Items[1];

            Open(menu);

            Assert.IsFalse(one.Command.CanExecute(null));
            Assert.IsFalse(one.IsChecked);
            Assert.AreEqual(string.Join(Environment.NewLine, "A", "Does one.", reason), one.ToolTip);
            Assert.IsFalse(two.Command.CanExecute(null));
            StringAssert.Contains((string)two.ToolTip, "No state.");

            reason = null;
            isOn = true;
            Open(menu);

            Assert.IsTrue(one.Command.CanExecute(null));
            Assert.IsTrue(one.IsChecked);
        });

    [TestMethod]
    public void ACommandRunsThroughTheHost_AndAFailureIsTheResultOfTheRun()
        => StaUiThread.Run(static () =>
        {
            int runs = 0;

            using SurfaceRig rig = Create(Extension("A",
                new ExtensionCommand("One", "One", _ =>
                {
                    runs++;

                    return Task.CompletedTask;
                }),
                new ExtensionCommand("Two", "Two", static _ => throw new InvalidOperationException("It broke."))));

            Assert.AreEqual(CommandRunOutcome.Completed, Run(rig, "extension.test.a.one").Outcome);
            Assert.AreEqual(1, runs);

            CommandRunResult failed = Run(rig, "extension.test.a.two");

            Assert.AreEqual(CommandRunOutcome.Failed, failed.Outcome);
            Assert.AreEqual("It broke.", failed.Exception?.Message);
        });

    [TestMethod]
    public void ThePaletteListsTheCommands()
        => StaUiThread.Run(static () =>
        {
            using SurfaceRig rig = Create(Extension("A", Command("One")));
            var rows = rig.Provider.GetRequiredService<CommandPaletteRows>();

            Assert.AreEqual(CommandPaletteRows.NoIconKey, rows.Refine(new QuickPickItem("extension.test.a.one", "One"))?.IconKey);
            Assert.IsNull(rows.Refine(new QuickPickItem("extension.test.a.other", "Other")));
        });

    [TestMethod]
    public void TheToolbarShowsTheCommandsThatTheUserPutsThere()
        => StaUiThread.Run(static () =>
        {
            string? reason = null;
            bool isOn = false;

            using SurfaceRig rig = Create(Extension("A",
                Command("One") with { Unavailable = () => reason },
                new ExtensionCommand("Two", "Two", _ =>
                {
                    isOn = !isOn;

                    return Task.CompletedTask;
                }) { IsChecked = () => isOn },
                Command("Three") with { IsChecked = () => !isOn }));

            _ = rig.Workspace.Settings.SetAsync(UiStateSettings.ToolbarButtons, ["Undo", "extension.test.a.one", "extension.test.a.two", "extension.test.a.three", "extension.test.absent.one"]).Result;
            rig.Toolbar.BuildToolbar();

            ButtonBase[] buttons = [.. rig.Toolbar.ToolBarTray.ToolBars.Single().Items.OfType<ButtonBase>()];

            Assert.AreEqual(4, buttons.Length, "The one of an extension that does not run is left out.");
            Assert.IsTrue(buttons[1].Command.CanExecute(null));
            Assert.IsInstanceOfType(buttons[2], typeof(ToggleButton));
            Assert.IsFalse(((ToggleButton)buttons[2]).IsChecked);

            Run(rig, "extension.test.a.two");
            SurfaceRig.Pump();

            Assert.IsTrue(((ToggleButton)buttons[2]).IsChecked);
            Assert.IsFalse(((ToggleButton)buttons[3]).IsChecked, "The other commands of the extension are asked too.");

            reason = "Not now.";
            int asked = 0;
            buttons[1].Command.CanExecuteChanged += (_, _) => asked++;
            rig.Provider.GetRequiredService<ICommandStates>().Refresh();
            SurfaceRig.Pump();

            Assert.AreEqual(1, asked);
            Assert.IsFalse(buttons[1].Command.CanExecute(null));
        });

    [TestMethod]
    public void TheWindowOfTheToolbarOffersTheCommandsByTheirTitle()
        => StaUiThread.Run(static () =>
        {
            using SurfaceRig rig = Create(Extension("A", new ExtensionCommand("One", "Do one", static _ => Task.CompletedTask)));

            ToolBarLayoutEntry entry = rig.Provider.GetRequiredService<ExtensionToolbarButtons>().GetEntries().Single();

            Assert.AreEqual(("extension.test.a.one", "Do one"), (entry.Name, entry.Title));
            Assert.IsNotNull(entry.Icon);
        });

    [TestMethod]
    public void AnIconThatCannotBeRead_IsNone()
        => StaUiThread.Run(static () =>
        {
            var icons = new ExtensionIcons(new ExtensionCommands([Extension("A", Command("One") with { Icon = "Absent.png" }, Command("Two") with { Icon = "TombEditor.dll" }, Command("Three"))]));

            Assert.IsNull(icons.Find("extension.test.a.one"));
            Assert.IsNull(icons.Find("extension.test.a.two"));
            Assert.IsNull(icons.Find("extension.test.a.three"));
        });

    [TestMethod]
    [DataRow(0, 0, false)]
    [DataRow(12, 40, false)]
    [DataRow(20, 0, false)]
    [DataRow(45, 20, true, DisplayName = "Only the pixels are damaged, which some versions of the decoder read")]
    public void ADamagedPicture_IsNoIcon(int intactBytes, int wrongBytes, bool canBeRead)
        => StaUiThread.Run(() =>
        {
            byte[] picture = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
            string file = Path.Combine(Directory.CreateTempSubdirectory("icon").FullName, "icon.png");

            File.WriteAllBytes(file, [.. picture.Take(intactBytes), .. Enumerable.Repeat((byte)0xAA, wrongBytes)]);

            var icons = new ExtensionIcons(new ExtensionCommands([Extension("A", Command("One") with { Icon = file })]));

            // Finding it throws nothing in either case.
            Assert.IsTrue(icons.Find("extension.test.a.one") is null || canBeRead);
        });

    [TestMethod]
    public void AWantedKeyIsGivenOnlyWhenNoOtherCommandHasIt()
    {
        var commands = new ExtensionCommands(
        [
            Extension("A",
                Command("Free") with { DefaultKey = "Ctrl+Alt+Shift+F11" },
                Command("OfTheEditor") with { DefaultKey = "Ctrl+Z" },
                Command("Camera") with { DefaultKey = "Up" },
                Command("Nonsense") with { DefaultKey = "Ctrl+Nothing" },
                Command("None")),
            Extension("B", Command("Second") with { DefaultKey = "Ctrl+Alt+Shift+F11" })
        ]);

        var editorKeys = new TombEditorKeyContributor(static () => KeyboardLayout.Qwerty);
        WorkbenchKeyBinding[] bindings = [.. new ExtensionKeyContributor(commands, [editorKeys], EditorKeyMap.CanBeCommandKey).CreateKeyBindings(PrimaryModifierProfile.Windows)];

        CollectionAssert.AreEqual(
            new[] { "extension.test.a.free", "extension.test.a.oftheeditor", "extension.test.a.camera", "extension.test.a.nonsense", "extension.test.a.none", "extension.test.b.second" },
            bindings.Select(static binding => binding.CommandId).ToArray());
        CollectionAssert.AreEqual(new[] { 1, 0, 0, 0, 0, 0 }, bindings.Select(static binding => binding.DefaultBindings.Count).ToArray());
    }

    [TestMethod]
    public void AKeyThatTheUserGaveToAnotherCommand_StaysWithIt()
        => StaUiThread.Run(static () =>
        {
            string userFile = KeyboardDialogLauncherTests.FileText("Undo", "F9");
            var commands = new ExtensionCommands([Extension("A", Command("One") with { DefaultKey = "F9" })]);

            using (var rig = TombEditorKeyRig.Create(extensions: commands))
                Assert.AreEqual("F9", rig.Keys.GetDisplayText("extension.test.a.one"));

            using (var rig = TombEditorKeyRig.Create(initialFile: userFile, extensions: commands))
            {
                Assert.IsNull(rig.Keys.RejectionReason);
                Assert.AreEqual("F9", rig.Keys.GetDisplayText("Undo"));
                Assert.IsTrue(string.IsNullOrEmpty(rig.Keys.GetDisplayText("extension.test.a.one")));
            }
        });

    private static SurfaceRig Create(params RunningExtension[] extensions)
        => SurfaceRig.Create(configure: services => services.AddSingleton(new ExtensionCommands(extensions)));

    private static RunningExtension Extension(string name, params ExtensionCommand[] commands)
        => new(new("Test." + name, name, "1.0", "Someone", string.Empty, name + ".dll"), AppContext.BaseDirectory, commands, []);

    private static ExtensionCommand Command(string name)
        => new(name, name, static _ => Task.CompletedTask);

    private static CommandRunResult Run(SurfaceRig rig, string id)
        => rig.Host.RunAsync(new CommandRunRequest(id)).GetAwaiter().GetResult();

    private static void Open(MenuItem menu)
        => menu.RaiseEvent(new RoutedEventArgs(MenuItem.SubmenuOpenedEvent, menu));

    private static string Describe(MenuItem menu)
        => string.Join("; ", menu.Items.OfType<MenuItem>().Select(static item => item.Header + (item.HasItems ? $"({Describe(item)})" : string.Empty)));
}
