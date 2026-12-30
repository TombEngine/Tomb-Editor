using AvalonDock.Layout;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using TestSupport;
using TombEditor.Commands;
using TombEditor.Extensions;
using TombEditor.Features.Extensions;
using TombEditor.Settings;
using TombEditor.Tests.Surfaces;
using TombLib.Extensions;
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

    [TestMethod]
    [Timeout(240000)]
    public void AContentThatThrows_DoesNotStopTheLoadOfALayout() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();

        Use(folder, isOn: true, (rig, dock) =>
        {
            ExtensionPanelEntry notes = FindNotes(rig);
            string without = Save(rig);

            dock.Show(notes);
            SurfaceRig.Pump();

            string with = Save(rig);
            var content = (Canvas)notes.Content.Child;

            CheckIsWhole(isShown: true);

            // It throws as soon as it is hidden: here with a click on another tab, and then with a load.
            content.Tag = "hide";
            CheckIsWhole(isShown: true);
            Load(rig, with);
            content.Tag = null;
            CheckIsWhole(isShown: true);
            Assert.AreSame(content, notes.Content.Child, "The content is the one from before.");

            Load(rig, without);
            CheckIsWhole(isShown: false);
            Load(rig, with);
            CheckIsWhole(isShown: true);
            Assert.AreSame(content, notes.Content.Child);

            // A layout that cannot be read leaves everything as it was.
            Assert.ThrowsException<TargetInvocationException>(() => Load(rig, "<LayoutRoot>"));
            SurfaceRig.Pump();
            CheckIsWhole(isShown: true);
            Assert.AreSame(content, notes.Content.Child);

            // One that cannot be shown again is replaced, and the panel stays.
            content.Tag = "show";
            Load(rig, with);
            CheckIsWhole(isShown: true);
            Assert.IsInstanceOfType(notes.Content.Child, typeof(StackPanel));
            Load(rig, with);
            CheckIsWhole(isShown: true);

            void CheckIsWhole(bool isShown)
            {
                Assert.IsTrue(rig.Window.editorAreaHost.IsVisible, "The main view is there.");
                Assert.AreEqual(isShown, notes.IsShown);
                Assert.AreEqual(isShown, notes.Content.IsVisible);

                // The panel of the editor is a tab behind that of the extension.
                Panels(rig).Single(static panel => panel.ContentId == "texturePanel").IsSelected = true;
                SurfaceRig.Pump();
                Assert.IsTrue(rig.Window.texturePanelView.IsVisible, "The panel of the editor is there.");

                if (isShown)
                    Find(rig)!.IsSelected = true;

                SurfaceRig.Pump();
            }
        });
    });

    [TestMethod]
    [Timeout(240000)]
    public void AContentHearsOnceThatItIsHiddenAndShown_AndItsOwnVisibilityStays() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();

        Use(folder, isOn: true, (rig, dock) =>
        {
            ExtensionPanelEntry notes = FindNotes(rig);

            dock.Show(notes);
            SurfaceRig.Pump();

            var content = (Canvas)notes.Content.Child;
            var heard = new List<bool>();
            var source = new Border { Tag = Visibility.Visible };
            BindingExpressionBase binding = content.SetBinding(UIElement.VisibilityProperty, new Binding(nameof(source.Tag)) { Source = source });

            content.IsVisibleChanged += (_, _) => heard.Add(content.IsVisible);

            Check("another tab", () => FindTextures().IsSelected = true, () => Find(rig)!.IsSelected = true);
            Check("hidden", () => dock.Hide(notes), () => dock.Show(notes));
            Check("the side bar", () => Find(rig)!.ToggleAutoHide(), () => Find(rig)!.ToggleAutoHide());

            // What it throws is one fault each time, and three take it out.
            content.Tag = "hide";

            for (int i = 0; i < 2; i++)
            {
                FindTextures().IsSelected = true;
                SurfaceRig.Pump();
                Assert.IsFalse(content.IsVisible);
                Assert.IsTrue(rig.Window.texturePanelView.IsVisible);
                Find(rig)!.IsSelected = true;
                SurfaceRig.Pump();
                Assert.IsTrue(content.IsVisible);
                Assert.AreSame(content, notes.Content.Child);
            }

            content.Tag = null;

            // One that hides itself is hidden before and after.
            source.Tag = Visibility.Collapsed;
            heard.Clear();
            FindTextures().IsSelected = true;
            SurfaceRig.Pump();
            Find(rig)!.IsSelected = true;
            SurfaceRig.Pump();
            Assert.AreEqual(0, heard.Count);
            Assert.AreEqual(Visibility.Collapsed, content.Visibility);

            void Check(string name, Action hide, Action show)
            {
                heard.Clear();
                hide();
                SurfaceRig.Pump();
                Assert.AreEqual("False", string.Join(", ", heard), name);
                Assert.IsFalse(content.IsVisible, name);
                show();
                SurfaceRig.Pump();
                Find(rig)!.IsSelected = true;
                SurfaceRig.Pump();
                Assert.AreEqual("False, True", string.Join(", ", heard), name);
                Assert.IsTrue(content.IsVisible, name);
                Assert.AreSame(binding, BindingOperations.GetBindingExpressionBase(content, UIElement.VisibilityProperty), name);
                Assert.AreEqual(Visibility.Visible, content.Visibility, name);
            }

            LayoutAnchorable FindTextures()
                => Panels(rig).Single(static panel => panel.ContentId == "texturePanel");
        });
    });

    [TestMethod]
    [Timeout(240000)]
    [DataRow(false)]
    [DataRow(true)]
    public void AContentThatShowsOrHidesItsOwnPanel_WhenItIsHiddenOrShown_LeavesOnePanel(bool isShown) => StaUiThread.Run(() =>
    {
        using var folder = new ExtensionFolder();

        Use(folder, isOn: true, (rig, dock) =>
        {
            ExtensionPanelEntry notes = FindNotes(rig);
            IExtensionPanels panels = rig.Provider.GetRequiredService<ExtensionPanels>().For(notes.Extension);

            rig.Provider.GetRequiredService<ExtensionProgram>().AnnounceReady();
            dock.Show(notes);
            SurfaceRig.Pump();

            var content = (Canvas)notes.Content.Child;
            Task<ShowOutcome>? asked = null;
            bool isAsking = false;

            content.IsVisibleChanged += (_, _) =>
            {
                if (!isAsking || content.IsVisible == isShown)
                    return;

                isAsking = false;
                asked = AskAsync();
            };

            // The dock hides and shows it in the first step or in the second one.
            Check("another tab", () => Panels(rig).Single(static panel => panel.ContentId == "texturePanel").IsSelected = true, () => Find(rig)!.IsSelected = true);
            Check("hidden", () => dock.Hide(notes), () => dock.Show(notes));
            Check("the side bar", () => Find(rig)!.ToggleAutoHide(), () => { });
            Check("floating", () => Find(rig)!.Float(), () => { });
            Check("floating, hidden", () => dock.Hide(notes), () => dock.Show(notes));

            void Check(string name, Action first, Action second)
            {
                asked = null;
                isAsking = true;
                first();
                SurfaceRig.Pump();
                second();
                SurfaceRig.Pump();

                if (asked is not null)
                {
                    StaUiThread.Wait(asked, TimeSpan.FromSeconds(30));
                    Assert.AreNotEqual(OutcomeKind.Refused, asked.Result.Kind, name + ": " + asked.Result.Reason);
                }

                isAsking = false;
                SurfaceRig.Pump();
                Assert.AreEqual(1, Panels(rig).Count(static panel => panel.ContentId == NotesId), name);
                Assert.IsNotInstanceOfType(notes.Content.Child, typeof(StackPanel), name);
                Assert.AreEqual(!Find(rig)!.IsHidden, notes.IsShown, name);

                // The next way begins with the panel at its place.
                dock.Show(notes);
                SurfaceRig.Pump();
                Assert.IsTrue(content.IsVisible, name);
                Assert.AreSame(content, notes.Content.Child, name);
            }

            // As an extension does it, which goes on in the UI thread.
            async Task<ShowOutcome> AskAsync()
            {
                Thread thread = Thread.CurrentThread;
                Task<ShowOutcome> call = isShown ? panels.ShowAsync("notes") : panels.HideAsync("notes");

                Assert.IsFalse(call.IsCompleted);
                ShowOutcome outcome = await call;
                Assert.AreSame(thread, Thread.CurrentThread);

                return outcome;
            }
        });
    });

    [TestMethod]
    [Timeout(240000)]
    public void AnExtensionThatShowsItsPanel_LeavesTheKeyboardWhereItIs() => StaUiThread.Run(static () =>
    {
        using var folder = new ExtensionFolder();

        Use(folder, isOn: true, (rig, dock) =>
        {
            ExtensionPanelEntry notes = FindNotes(rig);
            Window window = Window.GetWindow(rig.Window.dockManager);
            var elsewhere = new TextBox();
            var view = (HwndHost)rig.Window.panel3DHost.Child;

            rig.Window.editorAreaHost.Children.Insert(0, elsewhere);
            SurfaceRig.Pump();

            Check("docked, the first time");
            Check("docked, the second time");
            Find(rig)!.Float();
            SurfaceRig.Pump();
            Assert.IsTrue(Find(rig)!.IsFloating);
            Check("floating");

            // The dock remembers which element of a panel had the focus.
            Assert.IsTrue(((Canvas)notes.Content.Child).Children[0].Focus());
            SurfaceRig.Pump();
            Check("floating, after the user was in it");

            string floating = Save(rig);

            dock.Hide(notes);
            SurfaceRig.Pump();

            string hidden = Save(rig);

            Load(rig, hidden);
            Check("floating, the first time after the layout was loaded");
            Load(rig, floating);
            Check("floating, after it was loaded and hidden");

            void Check(string name)
            {
                dock.Hide(notes);
                SurfaceRig.Pump();
                _ = window.Activate();
                Assert.IsTrue(elsewhere.Focus(), name);
                SurfaceRig.Pump();
                Show(name);
                Assert.AreSame(elsewhere, Keyboard.FocusedElement, name);

                // The 3D view has a window of its own, which has the keyboard without WPF.
                dock.Hide(notes);
                SurfaceRig.Pump();
                _ = window.Activate();
                _ = SetFocus(view.Handle);
                SurfaceRig.Pump();
                Assert.AreEqual(view.Handle, GetFocus(), name);
                Show(name + ", from the 3D view");
                Assert.AreEqual(view.Handle, GetFocus(), name + ", from the 3D view");
            }

            void Show(string name)
            {
                object? active = rig.Window.dockManager.ActiveContent;

                Assert.IsTrue(window.IsActive, name + ", before");
                dock.Show(notes);
                SurfaceRig.Pump();
                Assert.IsTrue(notes.IsShown, name);
                Assert.IsTrue(notes.Content.IsVisible, name);
                Assert.IsTrue(window.IsActive, name);
                Assert.AreSame(active, rig.Window.dockManager.ActiveContent, name);
            }
        });
    });

    [DllImport("user32.dll")]
    private static extern nint GetFocus();

    [DllImport("user32.dll")]
    private static extern nint SetFocus(nint window);

    // The window of the editor with the extension, and with the arrangement that it has when it opens.
    [TestMethod]
    public void MsgAfterSideBar() => TryMessage(true, false, true);

    [TestMethod]
    public void MsgWithoutSideBar() => TryMessage(false, false, true);

    [TestMethod]
    public void ThrowWithoutSideBar() => TryMessage(false, true, false);

    [TestMethod]
    public void ThrowSilent() => TryMessage(true, true, false, silent: true);

    [TestMethod]
    public void AgainGoneOld()
    {
        Environment.SetEnvironmentVariable("TE_KEEP_LAYOUT", "1");
        TryMessage(false, true, false, earlier: 90);
    }

    [TestMethod]
    public void AgainShownOld()
    {
        Environment.SetEnvironmentVariable("TE_KEEP_LAYOUT", "1");
        TryMessage(false, true, false, earlier: 2);
    }

    [TestMethod]
    public void AgainGoneNew()
    {
        Environment.SetEnvironmentVariable("TE_KEEP_LAYOUT", "0");
        TryMessage(false, true, false, earlier: 90);
    }

    [TestMethod]
    public void AgainShownNew()
    {
        Environment.SetEnvironmentVariable("TE_KEEP_LAYOUT", "0");
        TryMessage(false, true, false, earlier: 2);
    }

    [TestMethod]
    public void SmallerGoneOld()
    {
        Environment.SetEnvironmentVariable("TE_KEEP_LAYOUT", "0");
        Environment.SetEnvironmentVariable("TE_POST_ALL", "0");
        TryMessage(false, true, false, earlier: 200, getsSmaller: true);
    }

    [TestMethod]
    public void SmallerShownOld()
    {
        Environment.SetEnvironmentVariable("TE_KEEP_LAYOUT", "0");
        Environment.SetEnvironmentVariable("TE_POST_ALL", "0");
        TryMessage(false, true, false, earlier: 20, getsSmaller: true);
    }

    [TestMethod]
    public void SmallerGoneNew()
    {
        Environment.SetEnvironmentVariable("TE_KEEP_LAYOUT", "0");
        Environment.SetEnvironmentVariable("TE_POST_ALL", "1");
        TryMessage(false, true, false, earlier: 200, getsSmaller: true);
    }

    [TestMethod]
    public void SmallerShownNew()
    {
        Environment.SetEnvironmentVariable("TE_KEEP_LAYOUT", "0");
        Environment.SetEnvironmentVariable("TE_POST_ALL", "1");
        TryMessage(false, true, false, earlier: 20, getsSmaller: true);
    }

    [TestMethod]
    public void AgainShownPosted()
    {
        Environment.SetEnvironmentVariable("TE_KEEP_LAYOUT", "0");
        Environment.SetEnvironmentVariable("TE_POST_ALL", "1");
        TryMessage(false, true, false, earlier: 2);
    }

    [TestMethod]
    public void ThrowVisible() => TryMessage(true, true, false, left: 0);

    private static void TryMessage(bool sideBar, bool throws, bool notify, bool silent = false, double left = -10000, int earlier = 0, bool getsSmaller = false) => StaUiThread.Run(() =>
    {
        using var folder = new ExtensionFolder();

        Use(folder, isOn: true, (rig, dock) =>
        {
            dock.Show(FindNotes(rig));
            SurfaceRig.Pump();

            LayoutAnchorable Texture() => Panels(rig).Single(static panel => panel.ContentId == "texturePanel");
            var content = (Canvas)FindNotes(rig).Content.Child;

            if (earlier > 0)
                rig.Provider.GetRequiredService<TombEditor.Notifications.INotificationService>().Notify(getsSmaller ? "Saved " + new string('w', 400) : "Saved it", TombLib.Utils.PopupType.Info, true);

            for (int wait = 0; wait < earlier; wait++)
            {
                SurfaceRig.Pump();
                Thread.Sleep(20);
            }

            if (getsSmaller)
            {
                var anchor = (FrameworkElement)rig.Window.panel3DHost.Child;
                SurfaceRig.Step($"view {anchor.ActualWidth}x{anchor.ActualHeight}, messages {string.Join(", ", Application.Current.Windows.Cast<Window>().Where(static window => window.GetType().Name == "ToastWindow").Select(static window => $"{window.ActualWidth}x{window.ActualHeight} {window.IsVisible}"))}");
                anchor.Width = 150;
                SurfaceRig.Pump();
                SurfaceRig.Step($"view {anchor.ActualWidth}");
            }

            for (int i = 0; i < 3; i++)
            {
                if (sideBar)
                {
                    Find(rig)!.ToggleAutoHide();
                    SurfaceRig.Pump();
                    Find(rig)!.ToggleAutoHide();
                    SurfaceRig.Pump();
                    Find(rig)!.IsSelected = true;
                    SurfaceRig.Pump();
                }

                content.Tag = throws && i == 0 ? "hide" : null;

                if (notify)
                    rig.Provider.GetRequiredService<TombEditor.Notifications.INotificationService>().Notify("A message", TombLib.Utils.PopupType.Error, true);

                for (int turn = 0; turn < 2; turn++)
                {
                    Texture().IsSelected = true;
                    SurfaceRig.Pump();
                    Find(rig)!.IsSelected = true;
                    SurfaceRig.Pump();
                }

                content.Tag = null;

                for (int wait = 0; wait < 60; wait++)
                {
                    SurfaceRig.Pump();
                    Thread.Sleep(20);
                }
            }
        }, left, silent);
    });

    private static void Use(ExtensionFolder folder, bool isOn, Action<SurfaceRig, ExtensionDock> work, double left = -10000, bool silent = false, [System.Runtime.CompilerServices.CallerMemberName] string test = "")
    {
        SurfaceRig.Step("begin " + test);
        const string Name = "Panels";

        if (isOn && !Directory.Exists(Path.Combine(folder.Path, Name)))
            folder.AddForBothEditors(Name, "TombEditor", PanelExtension.Code, typeof(ExtensionPanel).Assembly.Location);

        using var rig = SurfaceRig.Create(
            configure: services => (silent ? services.AddSingleton(new Mock<TombEditor.Notifications.INotificationService>().Object) : services).AddSingleton(new ExtensionEnvironment(SuiteUserData.TombEditor, "Tomb Editor", folder.Path, Path.Combine(folder.Path, "Data"), static () => "en")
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

        using var shown = new ShownContent(rig.Window, 1600, 1000, left);

        work(rig, rig.Provider.GetRequiredService<ExtensionDock>());
        SurfaceRig.Step("end " + test);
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
