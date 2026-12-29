using AvalonDock.Layout;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Extensions;
using TombEditor.Features.Extensions;
using TombEditor.Settings;
using TombEditor.Tests.Surfaces;
using TombLib.Extensions.Hosting;
using TombLib.Extensions.Wpf;
using TombLib.Utils;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Settings;
using TombLib.Workbench.Wpf.Extensions;
using TombLib.Workbench.Wpf.Extensions.Panels;
using TombLib.Workbench.Wpf.Input;

namespace TombEditor.Tests.Features.Extensions;

/// <summary>
/// The panels of extensions in the dock of the real main window: they keep their place in the layouts of the user, also while their extension does not run, and a layout without them is as it always was.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ExtensionDockTests
{
    private const string NotesId = "ext:test.Panels/notes";

    [TestMethod]
    [Timeout(240000)]
    public void APanelKeepsItsPlace_WhileItsExtensionIsOff_AndGoesWithTheExtension() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();
        using var other = new ExtensionFolder();
        var places = new Dictionary<string, (string Place, string Layout)>();

        Use(folder, isOn: true, (rig, dock) =>
        {
            ExtensionPanelEntry notes = FindNotes(rig);

            dock.Show(notes);
            SurfaceRig.Pump();
            StringAssert.Contains(Describe(rig), "texturePanel", "A new panel is a tab beside the one of the editor.");
            Add("tab", static _ => { });
            Add("alone", panel =>
            {
                panel.Parent.RemoveChild(panel);
                panel.AddToLayout(rig.Window.dockManager, AnchorableShowStrategy.Left | AnchorableShowStrategy.Most);
            });
            Add("in the side bar", static panel => panel.ToggleAutoHide());
            Add("floating", static panel => panel.Float());
            Add("hidden by the user", static panel => panel.Hide());

            void Add(string name, Action<LayoutAnchorable> move)
            {
                move(Find(rig)!);
                SurfaceRig.Pump();
                places.Add(name, (Describe(rig), Save(rig)));
                Assert.AreEqual(!Find(rig)!.IsHidden, notes.IsShown, name);

                // The next one begins with the tab.
                if (places.Count > 1)
                {
                    Load(rig, places["tab"].Layout);
                    Assert.AreEqual(places["tab"].Place, Describe(rig));
                }
            }
        });

        Assert.AreEqual(places.Count, places.Values.Select(static value => value.Place).Distinct().Count(), string.Join("\n", places.Values.Select(static value => value.Place)));

        Use(folder, isOn: false, (rig, _) =>
        {
            foreach ((string name, (string place, string layout)) in places.ToArray())
            {
                Load(rig, layout);
                Assert.IsTrue(Find(rig)!.IsHidden, name);
                Load(rig, Save(rig));
                Assert.IsTrue(Find(rig)!.IsHidden, name + ", the second time");
                places[name] = (place, Save(rig));
            }
        });

        Use(folder, isOn: true, (rig, _) =>
        {
            foreach ((string name, (string place, string layout)) in places)
            {
                Load(rig, layout);
                Assert.AreEqual(place, Describe(rig), name);
                Assert.AreEqual(NotesId, Find(rig)!.ContentId, name);
                Assert.AreEqual(name != "hidden by the user", FindNotes(rig).IsShown, name);
                Assert.AreEqual(FindNotes(rig).Content, Find(rig)!.Content, name);
            }
        });

        Use(other, isOn: false, (rig, _) =>
        {
            string before = Save(rig);

            foreach ((string name, (string _, string layout)) in places)
            {
                Load(rig, layout);
                Assert.IsNull(Find(rig), name);
            }

            Assert.IsFalse(Save(rig).Contains("ext:"));
            Load(rig, before);
            Assert.AreEqual(Simplify(before), Simplify(Save(rig)), "A layout from before is as it was.");
        });
    });

    [TestMethod]
    [Timeout(240000)]
    public void ALayoutWithoutAPanelIsAsItWas_AndEachLayoutHasItsOwnPanels() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();
        string without = string.Empty;

        Use(folder, isOn: false, (rig, _) => without = Simplify(Save(rig)));
        Use(folder, isOn: true, (rig, dock) =>
        {
            Assert.AreEqual(without, Simplify(Save(rig)));

            ExtensionPanelEntry notes = FindNotes(rig);

            _ = rig.Workspace.Settings.SetAsync(UiStateSettings.SavedLayouts, [LayoutState.Default with { Name = "With" }, LayoutState.Default with { Name = "Without" }]).Result;
            Invoke(rig.Window, "SwitchLayout", 0);
            SurfaceRig.Pump();
            dock.Show(notes);
            Invoke(rig.Window, "SwitchLayout", 1);
            SurfaceRig.Pump();
            Assert.IsFalse(notes.IsShown);
            Assert.IsNull(Find(rig));

            Invoke(rig.Window, "SwitchLayout", 0);
            SurfaceRig.Pump();
            Assert.IsTrue(notes.IsShown);

            Invoke(rig.Window, "SwitchLayout", -1);
            SurfaceRig.Pump();
            Assert.IsFalse(notes.IsShown, "The layout of the program has no panel of an extension.");
            dock.Show(notes);
            Assert.IsTrue(notes.IsShown);
        });
    });

    [TestMethod]
    [Timeout(240000)]
    public void TheMenuShowsAndHidesAPanel_AndTheFocusStaysInTheLevel() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();

        Use(folder, isOn: true, (rig, dock) =>
        {
            ExtensionPanelEntry notes = FindNotes(rig);
            MenuItem item = rig.Window.windowMenu.Items.OfType<MenuItem>().Single(static item => item.Header as string == "My__Notes");
            object? active = rig.Window.dockManager.ActiveContent;
            string[] others = Panels(rig).Where(static panel => panel is { IsSelected: true, ContentId: not "texturePanel" }).Select(static panel => panel.ContentId).ToArray();

            item.Command.Execute(null);
            SurfaceRig.Pump();
            Assert.IsTrue(notes.IsShown);
            Assert.AreEqual(active, rig.Window.dockManager.ActiveContent, "The panel is in front, and the focus stays where it was.");
            Assert.IsFalse(Find(rig)!.IsActive);
            Assert.AreEqual("My_Notes", Find(rig)!.Title);
            Assert.IsNotNull(Find(rig)!.IconSource);
            CollectionAssert.IsSubsetOf(others, Panels(rig).Where(static panel => panel.IsSelected).Select(static panel => panel.ContentId).ToArray());

            var content = (FrameworkElement)notes.Content.Child;
            Assert.IsInstanceOfType(content, typeof(Canvas));

            // The user closes it with the button of the panel.
            Find(rig)!.Hide();
            SurfaceRig.Pump();
            Assert.IsFalse(notes.IsShown);
            item.Command.Execute(null);
            SurfaceRig.Pump();
            Assert.IsTrue(notes.IsShown);
            Assert.AreEqual(content, notes.Content.Child, "The content is made once.");
            item.Command.Execute(null);
            Assert.IsTrue(Find(rig)!.IsHidden);

            // The group that it was in is gone.
            LayoutAnchorablePane group = Panels(rig).Single(static panel => panel.ContentId == "texturePanel").Parent as LayoutAnchorablePane ?? throw new InvalidOperationException();

            foreach (LayoutAnchorable other in group.Children.ToArray())
                other.Float();

            SurfaceRig.Pump();
            item.Command.Execute(null);
            SurfaceRig.Pump();
            Assert.IsFalse(Find(rig)!.IsHidden);
            Assert.IsTrue(notes.IsShown);

            // A panel that wants to be seen comes once.
            ExtensionPanelEntry tips = rig.Provider.GetRequiredService<ExtensionPanels>().Find("ext:test.Panels/tips")!;

            Assert.IsFalse(tips.IsShown);
            dock.ShowNew();
            Assert.IsTrue(tips.IsShown);
            dock.Hide(tips);
            dock.ShowNew();
            Assert.IsFalse(tips.IsShown);
        });
    });

    [TestMethod]
    [Timeout(240000)]
    public void TheKeysOfAPanelBelongToIt_AndTheShortcutsOfTheEditorGoOn() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();

        Use(folder, isOn: true, (rig, dock) =>
        {
            dock.Show(FindNotes(rig));
            SurfaceRig.Pump();

            var button = (Button)((Canvas)FindNotes(rig).Content.Child).Children[1];
            IInputElement focused = button;
            var focus = new Mock<IEditorFocusProbe>();

            focus.SetupGet(static probe => probe.IsEditorFocused).Returns(true);

            var gate = new TombEditorKeyGate(Mock.Of<IKeyGateCamera>(), rig.Provider.GetRequiredService<WorkbenchKeyBindingsFactory>().GetAsync().Result, focus.Object, () => focused);

            foreach ((Key key, ModifierKeys modifiers) in new[] { (Key.Delete, ModifierKeys.None), (Key.Q, ModifierKeys.None), (Key.Enter, ModifierKeys.Shift), (Key.C, ModifierKeys.Control), (Key.Delete, ModifierKeys.Control) })
                Assert.AreEqual(KeyGateDecision.Ignore, Check(key, modifiers), $"{modifiers}+{key}");

            Assert.AreEqual(KeyGateDecision.DispatchAndPassOn, Check(Key.S, ModifierKeys.Control));
            Assert.AreEqual(KeyGateDecision.DispatchAndPassOn, Check(Key.Z, ModifierKeys.Control));
            Assert.AreEqual(KeyGateDecision.DispatchAndHandle, Check(Key.C, ModifierKeys.Alt));

            focused = new Button();
            Assert.AreEqual(KeyGateDecision.DispatchAndPassOn, Check(Key.Delete, ModifierKeys.None), "Elsewhere the key is that of the editor.");

            KeyGateDecision Check(Key key, ModifierKeys modifiers)
                => gate.Check(SyntheticKeyEvents.KeyDown(PresentationSource.FromVisual(button)!, key, modifiers));
        });
    });

    // The window of the editor with the extension, and with the arrangement that it has when it opens.
    private static void Use(ExtensionFolder folder, bool isOn, Action<SurfaceRig, ExtensionDock> work)
    {
        const string Name = "Panels";

        if (isOn && !Directory.Exists(Path.Combine(folder.Path, Name)))
            folder.AddForBothEditors(Name, "TombEditor", PanelExtension.Code, typeof(ExtensionPanel).Assembly.Location);

        using var rig = SurfaceRig.Create(
            configure: services => services.AddSingleton(new ExtensionEnvironment(SuiteUserData.TombEditor, "Tomb Editor", folder.Path, Path.Combine(folder.Path, "Data"), static () => "en")
            {
                ProgramLibrary = typeof(IOpenLevel).Assembly,
                MoreLibraries = [typeof(ExtensionPanel).Assembly]
            }),
            start: provider =>
            {
                var extensions = provider.GetRequiredService<ExtensionHost>();

                if (isOn)
                    _ = provider.GetRequiredService<ISettings>().SetAsync(ExtensionSettings.TurnedOn, ["test." + Name]).Result;

                extensions.Find();
                extensions.StartAsync().GetAwaiter().GetResult();
                Assert.AreEqual(0, extensions.Failures.Count, extensions.Failures.FirstOrDefault()?.Reason);
                Assert.AreEqual(isOn ? 1 : 0, extensions.Running.Count);
            });

        typeof(MainWindow).GetField("_defaultDockState", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(rig.Window, Save(rig));

        using var shown = new ShownContent(rig.Window, 1600, 1000);

        work(rig, rig.Provider.GetRequiredService<ExtensionDock>());
    }

    private static ExtensionPanelEntry FindNotes(SurfaceRig rig)
        => rig.Provider.GetRequiredService<ExtensionPanels>().Find(NotesId)!;

    private static IEnumerable<LayoutAnchorable> Panels(SurfaceRig rig)
        => rig.Window.dockManager.Layout.Descendents().OfType<LayoutAnchorable>();

    private static LayoutAnchorable? Find(SurfaceRig rig)
        => Panels(rig).SingleOrDefault(static panel => panel.ContentId?.StartsWith(NotesId) == true);

    // Where the panel is: the group with the panels in it, or the kind of place.
    private static string Describe(SurfaceRig rig)
    {
        LayoutAnchorable panel = Find(rig)!;
        string group = panel.Parent is ILayoutContainer parent ? string.Join(", ", parent.Children.OfType<LayoutAnchorable>().Select(static child => child.ContentId)) : string.Empty;

        return $"hidden {panel.IsHidden}, floating {panel.IsFloating}, side bar {panel.IsAutoHidden}, with {group}";
    }

    // Without the time of the last click and the sizes, which the dock rounds when it loads.
    private static string Simplify(string layout)
        => Regex.Replace(layout, " (LastActivationTimeStamp|DockWidth|DockHeight)=\"[^\"]*\"", string.Empty);

    private static string Save(SurfaceRig rig)
        => (string)Invoke(rig.Window, "SerializeDockState")!;

    private static void Load(SurfaceRig rig, string layout)
    {
        Invoke(rig.Window, "LoadDockState", layout);
        SurfaceRig.Pump();
    }

    private static object? Invoke(MainWindow window, string method, params object[] arguments)
        => typeof(MainWindow).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(window, arguments);
}
