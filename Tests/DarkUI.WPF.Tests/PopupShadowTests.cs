using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The popup templates draw their drop shadow in the colour of Color_Shadow (review 3, S7), so a theme that sets <c>widget.shadow</c> reaches them. The
/// effect ignores the alpha of its colour, so the strength stays the fixed Metric_DropShadow_Opacity on every theme.
/// </summary>
[TestClass]
public class PopupShadowTests
{
    private static readonly Color s_shadow = Color.FromArgb(0x80, 0x20, 0x10, 0x00);

    [TestMethod]
    public void TheContextMenuAndTheToolTip_DrawTheirShadowInTheColourOfTheShadowToken()
    {
        var definition = ThemeResolver.Resolve(
            "Shadow",
            VsCodeThemeKind.Dark,
            new Dictionary<string, Color>(),
            new Dictionary<string, Color> { ["Color_Shadow"] = s_shadow });

        DarkUiTestHost.Run(() =>
        {
            try
            {
                ThemeManager.Apply(definition);

                var menu = new ContextMenu();
                var tip = new ToolTip { Content = "Tip" };

                menu.Items.Add(new MenuItem { Header = "Item" });

                foreach (FrameworkElement popup in new FrameworkElement[] { menu, tip })
                {
                    var size = new Size(160, 80);

                    popup.Measure(size);
                    popup.Arrange(new Rect(size));
                    popup.UpdateLayout();

                    var effect = ElementKit.Descendants(popup).OfType<UIElement>().Select(static element => element.Effect).OfType<DropShadowEffect>().FirstOrDefault();

                    Assert.IsNotNull(effect, popup.GetType().Name);
                    Assert.AreEqual(Color.FromRgb(s_shadow.R, s_shadow.G, s_shadow.B), Color.FromRgb(effect.Color.R, effect.Color.G, effect.Color.B), popup.GetType().Name);
                    Assert.AreEqual(0.3, effect.Opacity, 0.0001, popup.GetType().Name);
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });
    }
}
