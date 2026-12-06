using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using DarkUI.WPF;
using TombLib.Workbench.Tests.Infrastructure;
using TombLib.WPF.Theming;

namespace TombLib.Workbench.Tests.Theming;

[TestClass]
public class HostedThemeRootsTests
{
    [TestMethod]
    public void ARegisteredRootFollowsAPaletteSwapThatAnElementHostWouldMiss()
    {
        WpfTestHost.Run(() =>
        {
            var text = new TextBlock { Text = "hosted" };
            var root = new Border { Child = text };

            text.SetResourceReference(TextBlock.ForegroundProperty, "Brush_Text");
            root.Measure(new Size(100, 100));

            try
            {
                ThemeManager.Apply(Theme.Dark);

                HostedThemeRoots.Register(root);
                HostedThemeRoots.Refresh(root);

                Color dark = ((SolidColorBrush)text.Foreground).Color;

                ThemeManager.Apply(Theme.Light);
                WpfTestHost.Flush();

                Color light = ((SolidColorBrush)text.Foreground).Color;

                Assert.AreNotEqual(dark, light, "The text of the hosted content kept the colour of the old palette.");
                Assert.AreEqual(ThemeTestKit.Resolve("Brush_Text"), light);
            }
            finally
            {
                HostedThemeRoots.Unregister(root);
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void ARegisteredRootGetsTheTextRenderingOfTheTheme_AndTheDefaultsBackOnASwitch()
    {
        WpfTestHost.Run(() =>
        {
            var root = new Border { Child = new TextBlock { Text = "hosted" } };

            try
            {
                ThemeManager.Apply(Theme.WinRoomEdit);
                HostedThemeRoots.Register(root);

                Assert.AreEqual(TextRenderingMode.Aliased, TextOptions.GetTextRenderingMode(root));
                Assert.AreEqual(TextFormattingMode.Display, TextOptions.GetTextFormattingMode(root));
                Assert.AreEqual(new FontFamily("Tahoma"), TextElement.GetFontFamily(root));

                ThemeManager.Apply(Theme.Dark);
                WpfTestHost.Flush();

                Assert.AreEqual(TextRenderingMode.Auto, TextOptions.GetTextRenderingMode(root));
                Assert.AreEqual(TextFormattingMode.Ideal, TextOptions.GetTextFormattingMode(root));
                Assert.AreEqual(SystemFonts.MessageFontFamily, TextElement.GetFontFamily(root));
            }
            finally
            {
                HostedThemeRoots.Unregister(root);
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void RefreshAllReachesAColourThatIsWrittenIntoTheApplicationResources()
    {
        WpfTestHost.Run(() =>
        {
            const string key = "HostedThemeRootsTest_Brush";

            var panel = new Border();
            var root = new Border { Child = panel };

            Application.Current.Resources[key] = Brushes.Red;
            panel.SetResourceReference(Border.BackgroundProperty, key);
            root.Measure(new Size(100, 100));

            try
            {
                HostedThemeRoots.Register(root);

                Application.Current.Resources[key] = Brushes.Blue;
                HostedThemeRoots.RefreshAll();

                Assert.AreSame(Brushes.Blue, panel.Background);
            }
            finally
            {
                HostedThemeRoots.Unregister(root);
                Application.Current.Resources.Remove(key);
            }
        });
    }

    [TestMethod]
    public void TheRootGetsTheTextColourOfThePaletteAsItsInheritedForeground()
    {
        WpfTestHost.Run(() =>
        {
            var child = new TextBlock();
            var root = new Border { Child = child };

            try
            {
                ThemeManager.Apply(Theme.Dark);
                HostedThemeRoots.Register(root);

                Assert.AreEqual(ThemeTestKit.Resolve("Brush_Text"), ((SolidColorBrush)child.GetValue(TextElement.ForegroundProperty)).Color);

                ThemeManager.Apply(Theme.Black);
                WpfTestHost.Flush();

                Assert.AreEqual(ThemeTestKit.Resolve("Brush_Text"), ((SolidColorBrush)child.GetValue(TextElement.ForegroundProperty)).Color);
            }
            finally
            {
                HostedThemeRoots.Unregister(root);
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }

    [TestMethod]
    public void ASwapOfThePaletteIsOneRefreshForTheWholeBurst()
    {
        WpfTestHost.Run(() =>
        {
            var root = new Border();

            try
            {
                HostedThemeRoots.Register(root);

                ThemeManager.Apply(Theme.Light);
                ThemeManager.Apply(Theme.Black);
                ThemeManager.Apply(Theme.Dark);
                WpfTestHost.Flush();

                Assert.AreEqual(1, root.Resources.MergedDictionaries.Count, "Each refresh must replace the marker of the last one.");
            }
            finally
            {
                HostedThemeRoots.Unregister(root);
            }
        });
    }
}
