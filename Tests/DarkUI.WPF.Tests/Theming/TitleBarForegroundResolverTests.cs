using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;
using DarkUI.WPF.Theming;
using DarkUI.WPF.Theming.VsCode;

namespace DarkUI.WPF.Tests.Theming;

/// <summary>
/// The minimum contrast of the title bar foreground (round 5, F78) is measured as the foreground is drawn over each surface that it sits on: the bar, and the bar under the fill of a hovered
/// or pressed button. A translucent foreground is a different color over each of them.
/// </summary>
[TestClass]
public class TitleBarForegroundResolverTests
{
    private static readonly Color s_face = Color.FromRgb(0x60, 0x60, 0x60);
    private static readonly string[] s_fills =
    [
        "Color_Button_Overlay_Hover",
        "Color_Button_Overlay_Pressed",
        "Color_Toolbar_Overlay_Hover",
        "Color_Toolbar_Overlay_Pressed"
    ];

    [TestMethod]
    public void ATranslucentForeground_ThatPassesOverTheBar_ButNotOverTheHoverFill_IsMovedUntilItPassesOverBoth()
    {
        // White at 60 percent over black is #999999, 7.4:1 over the bar; over a #606060 fill it is #BFBFBF, 3.4:1.
        Color translucent = Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF);

        Assert.IsTrue(Ratio(Over(translucent, Colors.Black), Colors.Black) >= 4.5, "The probe passes over the bar.");
        Assert.IsTrue(Ratio(Over(translucent, s_face), s_face) < 4.5, "The probe fails over the fill.");

        ThemeDefinition definition = ThemeResolver.Resolve(
            "Probe",
            VsCodeThemeKind.Dark,
            new Dictionary<string, Color> { ["titleBar.activeBackground"] = Colors.Black, ["titleBar.activeForeground"] = translucent },
            s_fills.ToDictionary(static name => name, static _ => s_face, StringComparer.Ordinal));

        Color foreground = definition.Colors["Color_TitleBar_Foreground"];

        Assert.AreEqual(255, foreground.A, "The result is opaque.");
        Assert.IsTrue(Ratio(foreground, Colors.Black) >= 4.5, "Over the bar: " + foreground);

        foreach (string fill in s_fills)
        {
            Color face = Over(definition.Colors[fill], Colors.Black);

            Assert.IsTrue(Ratio(Over(foreground, face), face) >= 4.5, fill + ": " + foreground + " over " + face);
        }
    }

    [TestMethod]
    public void AForeground_ThatPassesOverTheBarAndEveryFill_IsLeftAsItIs_TranslucentOrNot()
    {
        Color translucent = Color.FromArgb(0xE6, 0xFF, 0xFF, 0xFF);

        ThemeDefinition definition = ThemeResolver.Resolve(
            "Probe",
            VsCodeThemeKind.Dark,
            new Dictionary<string, Color> { ["titleBar.activeBackground"] = Colors.Black, ["titleBar.activeForeground"] = translucent },
            s_fills.ToDictionary(static name => name, static _ => Color.FromRgb(0x20, 0x20, 0x20), StringComparer.Ordinal));

        Assert.AreEqual(translucent, definition.Colors["Color_TitleBar_Foreground"]);
    }

    private static Color Over(Color top, Color below)
    {
        double alpha = top.A / 255.0;

        return Color.FromRgb(
            (byte)Math.Round((top.R * alpha) + (below.R * (1.0 - alpha))),
            (byte)Math.Round((top.G * alpha) + (below.G * (1.0 - alpha))),
            (byte)Math.Round((top.B * alpha) + (below.B * (1.0 - alpha))));
    }

    private static double Ratio(Color first, Color second)
        => WcagContrast.Ratio(first, second);
}
