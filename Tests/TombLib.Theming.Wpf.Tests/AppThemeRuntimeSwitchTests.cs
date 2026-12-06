using DarkUI.WPF;
using DarkUI.WPF.Theming;
using Nickelony.Toolkit.Modal.Wpf;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using TestSupport;
using TombLib.WPF.Theming;
using Winforms = System.Windows.Forms;

namespace TombLib.Theming.Wpf.Tests;

/// <summary>
/// A theme switch through the service reaches everything that is alive (slice G1, R9 plan section 8.2, the remainder of R3a): the templates of a live window, an
/// old alias key, a key that a contributor writes, a key of the dialogs bridge, and the content of an <c>ElementHost</c> in a WinForms form, which WPF does not
/// tell about a change of the application resources. Every switch is exactly one replace of the palette.
/// </summary>
[TestClass]
public class AppThemeRuntimeSwitchTests
{
    private const string Midnight = """
        {
          "name": "Midnight",
          "type": "dark",
          "colors": { "sideBar.background": "#102030", "editor.foreground": "#CCCCFF", "button.background": "#304050" },
          "darkui": { "Color_Focus": "#FF8800", "textRendering": "aliased" }
        }
        """;

    private static readonly ComponentResourceKey s_probeKey = new(typeof(AppThemeRuntimeSwitchTests), "Probe");

    [TestMethod]
    public void SwitchingDarkUserLightDark_RepaintsALiveWindowTheBridgesAndAnElementHostRoot_WithOneReplaceEach()
    {
        using var folder = new TempFolder();

        folder.Write("midnight.json", Midnight);

        StaUiThread.Run(() =>
        {
            using var themes = new AppThemeService(ThemingTestHost.CreateOptions(userFolder: folder.Path));

            _ = themes.AddContributor(new DialogsThemeBridge());
            _ = themes.AddContributor(new ProbeContributor());
            themes.ApplyStored();

            var button = new Button { Content = "Button", Width = 80, Height = 24 };
            var alias = new Border { Width = 40, Height = 20 };
            var probe = new Border { Width = 40, Height = 20 };
            var modal = new Border { Width = 40, Height = 20 };

            alias.SetResourceReference(Border.BackgroundProperty, "Brush_Background_ClickableControl");
            probe.SetResourceReference(Border.BackgroundProperty, s_probeKey);
            modal.SetResourceReference(Border.BackgroundProperty, ModalResourceKeys.ModalOverlayFrameBackground);

            var panel = new StackPanel { Children = { button, alias, probe, modal } };
            var window = new Window
            {
                Content = panel,
                Width = 300,
                Height = 300,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -10000,
                Top = -10000,
                ShowInTaskbar = false,
                ShowActivated = false
            };

            // The content of an ElementHost is no window: only HostedThemeRoots tells it about the switch.
            var hostedProbe = new Border { Width = 40, Height = 20 };
            var root = new Border { Child = hostedProbe };

            root.SetResourceReference(Border.BackgroundProperty, "Brush_Surface");
            hostedProbe.SetResourceReference(Border.BackgroundProperty, s_probeKey);
            HostedThemeRoots.Register(root);

            using var host = new Winforms.Integration.ElementHost { Dock = Winforms.DockStyle.Fill, Child = root };
            using var form = new Winforms.Form
            {
                StartPosition = Winforms.FormStartPosition.Manual,
                Location = new System.Drawing.Point(-10000, -10000),
                ShowInTaskbar = false,
                Size = new System.Drawing.Size(200, 100)
            };

            form.Controls.Add(host);

            var changes = new List<NotifyCollectionChangedAction>();
            int definitionChanges = 0;
            var notifier = (INotifyCollectionChanged)Application.Current.Resources.MergedDictionaries;

            void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
                => changes.Add(e.Action);

            void OnDefinitionChanged(ThemeDefinition definition)
                => definitionChanges++;

            try
            {
                window.Show();
                form.Show();

                notifier.CollectionChanged += OnCollectionChanged;
                ThemeManager.ThemeDefinitionChanged += OnDefinitionChanged;

                var seenSurfaces = new HashSet<Color>();

                foreach (string id in new[] { BuiltInThemes.Dark.Id, "user.midnight", BuiltInThemes.Light.Id, BuiltInThemes.Dark.Id })
                {
                    changes.Clear();
                    definitionChanges = 0;

                    themes.Preview(id);

                    CollectionAssert.AreEqual(new[] { NotifyCollectionChangedAction.Replace }, changes, $"{id}: one replace of the palette, nothing merged afterwards");
                    Assert.AreEqual(1, definitionChanges, $"{id}: one swap");

                    window.UpdateLayout();
                    Settle();

                    ThemeDefinition applied = ThemeManager.Current;
                    Color surface = applied.Colors["Color_Surface"];

                    _ = seenSurfaces.Add(surface);

                    Assert.AreEqual(applied.Colors["Color_Button_Background"], DrawnBackground(FirstDescendant<Border>(button)), $"{id}: the button of the template");
                    Assert.AreEqual(applied.Colors["Color_Control_Background"], DrawnBackground(alias), $"{id}: an old alias key");
                    Assert.AreEqual(surface, DrawnBackground(probe), $"{id}: the key of the contributor");
                    Assert.AreEqual(surface, DrawnBackground(modal), $"{id}: a key of the dialogs bridge");
                    Assert.IsInstanceOfType(window.TryFindResource(ModalResourceKeys.ModalWindowStyle), typeof(Style), $"{id}: the window style of the dialogs bridge");

                    Assert.AreEqual(surface, DrawnBackground(root), $"{id}: the surface of the root in the ElementHost");
                    Assert.AreEqual(surface, DrawnBackground(hostedProbe), $"{id}: the key of the contributor, resolved from the root");

                    TextRenderingMode expectedRendering = id == "user.midnight" ? TextRenderingMode.Aliased : TextRenderingMode.Auto;

                    Assert.AreEqual(expectedRendering, TextOptions.GetTextRenderingMode(root), $"{id}: the text rendering of the root");
                    Assert.AreEqual(expectedRendering, Application.Current.Resources["Text_RenderingMode"], $"{id}: the text rendering of the palette");
                }

                Assert.IsTrue(seenSurfaces.Count >= 3, "Dark, the user theme and Light draw three surfaces, or the test proves nothing.");
            }
            finally
            {
                notifier.CollectionChanged -= OnCollectionChanged;
                ThemeManager.ThemeDefinitionChanged -= OnDefinitionChanged;

                HostedThemeRoots.Unregister(root);
                form.Close();
                window.Close();
                ThemeManager.SetContributor(null);
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void TheBridgesAndTheContributor_RunOnAThemeThatSomethingElseApplies_AndWhenTheStoredThemeComesBack()
    {
        StaUiThread.Run(() =>
        {
            using var themes = new AppThemeService(ThemingTestHost.CreateOptions());

            _ = themes.AddContributor(new DialogsThemeBridge());
            _ = themes.AddContributor(new ProbeContributor());

            var modal = new Border { Width = 40, Height = 20 };
            var window = new Window { Content = modal, Width = 100, Height = 100, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false };

            modal.SetResourceReference(Border.BackgroundProperty, ModalResourceKeys.ModalOverlayFrameBackground);

            try
            {
                window.Show();

                // Apply, Reapply and a direct apply of ThemeManager (the host of a test, the Demo) all run the contributors.
                ThemeManager.Apply(Theme.Light);
                Settle();

                Assert.AreEqual(ThemeManager.Current.Colors["Color_Surface"], DrawnBackground(modal), "direct apply");

                ThemeManager.Apply(Theme.Black);
                themes.Reapply();
                Settle();

                Assert.AreEqual(ThemeManager.Current.Colors["Color_Surface"], DrawnBackground(modal), "reapply");

                themes.ApplyStored();
                Settle();

                Assert.AreEqual("Dark", ThemeManager.Current.Name);
                Assert.AreEqual(ThemeManager.Current.Colors["Color_Surface"], DrawnBackground(modal), "the way back");
            }
            finally
            {
                window.Close();
                ThemeManager.SetContributor(null);
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    // The runtime flush: what WPF queues at the Normal priority (the refresh of the hosted roots) and what a trigger settles at the idle priority.
    private static void Settle()
    {
        var frame = new DispatcherFrame();

        _ = Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => frame.Continue = false);
        Dispatcher.PushFrame(frame);
    }

    private static Color DrawnBackground(Border border)
        => ((SolidColorBrush)border.Background).Color;

    private static T FirstDescendant<T>(DependencyObject root)
        where T : DependencyObject
        => FindIn<T>(root) ?? throw new AssertFailedException($"{root.GetType().Name} has no {typeof(T).Name} descendant.");

    private static T? FindIn<T>(DependencyObject root)
        where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);

            if (child is T match)
                return match;

            if (FindIn<T>(child) is { } deeper)
                return deeper;
        }

        return null;
    }

    // A contributor of an application: one key that holds a brush of the surface colour of the theme that is about to be applied.
    private sealed class ProbeContributor : IThemeContributor
    {
        public int Order
            => 300;

        public void Contribute(ThemeContribution contribution)
            => contribution.Resources[s_probeKey] = new SolidColorBrush(contribution.Definition.Colors["Color_Surface"]);
    }
}
