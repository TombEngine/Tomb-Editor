using System.IO;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
using DarkUI.WPF;
using DarkUI.WPF.Theming;
using TestSupport;
using TombEditor.Features.Map2D;
using TombEditor.Settings;
using TombEditor.Tests.Infrastructure;
using TombLib.Rendering;
using TombLib.Theming.Wpf;
using TombLib.WPF.Theming;

namespace TombEditor.Tests.Features.Map2D;

/// <summary>
/// The palette of the 2D map can be read on every theme and on every background of the user, the rooms keep the view colors, and the classic look keeps its colors.
/// </summary>
[TestClass]
[DoNotParallelize]
public class Map2DPaletteTests
{
    private static readonly Map2DThemeColors s_dark = new(Color.FromRgb(0x3C, 0x3F, 0x41), Color.FromRgb(0xDC, 0xDC, 0xDC), Color.FromRgb(0x68, 0x97, 0xBB));

    [TestMethod]
    public void EveryShippedTheme_GivesAReadableMapOfItsOwnLightness()
        => StaUiThread.Run(() =>
        {
            DarkUiTestApplication.Install(Application.Current);

            string folder = Path.Combine(Path.GetTempPath(), "tomb-map-theme-" + Guid.NewGuid().ToString("N"));
            using var themes = new AppThemeService(new AppThemeOptions(ThemeSelectionStore.FromDelegates(static () => null, static (_, _) => default), folder));
            string[] ids = [.. themes.Catalog.Entries.Select(static entry => entry.Id)];

            Assert.IsTrue(ids.Length > BuiltInThemes.All.Count, "The VS Code themes that ship are there too.");

            try
            {
                foreach (string id in ids)
                {
                    themes.Preview(id);

                    var theme = Map2DThemeColors.Read();
                    Map2DPalette palette = Map2DPalette.Create(Map2DColors.MatchTheme, ColorScheme.Default, theme);
                    double surface = ColorContrast.GetLuminance(theme.Surface);
                    double sheet = ColorContrast.GetLuminance(palette.Sheet.Color);

                    // The sheet lies on the side of the panels that is away from their text.
                    Assert.AreEqual(ColorContrast.GetLuminance(theme.Text) > surface, sheet < surface || surface == 0.0, id);
                    AssertReadable(palette, id);
                    AssertRoomsStandOut(palette, id);
                }
            }
            finally
            {
                ThemeManager.Apply(Theme.Dark);
            }
        });

    [TestMethod]
    [DataRow(Map2DColors.MatchTheme)]
    [DataRow(Map2DColors.Classic)]
    public void ABackgroundOfTheUser_IsUsedAsItIsAndGetsReadableLinesAndTexts(Map2DColors look)
        => StaUiThread.Run(() =>
        {
            for (int gray = 0; gray < 255; gray += 3)
                Check(new Vector4(gray, gray, gray, 255.0f) / 255.0f);

            foreach (ColorScheme preset in new[] { ColorScheme.Gray, ColorScheme.Pastel, ColorScheme.Dark })
                Check(preset.Color2DBackground);

            Check(new Vector4(0.9f, 0.1f, 0.1f, 1.0f));
            Check(new Vector4(0.1f, 0.2f, 0.7f, 1.0f));

            void Check(Vector4 background)
            {
                Map2DPalette palette = Map2DPalette.Create(look, WithBackground(background), s_dark);

                Assert.AreEqual((byte)Math.Round(background.X * 255.0f), palette.Sheet.Color.R);
                Assert.AreEqual((byte)Math.Round(background.Y * 255.0f), palette.Sheet.Color.G);
                Assert.AreEqual((byte)Math.Round(background.Z * 255.0f), palette.Sheet.Color.B);
                AssertReadable(palette, $"{look} on {palette.Sheet.Color}");
            }
        });

    [TestMethod]
    [DataRow(Map2DColors.MatchTheme)]
    [DataRow(Map2DColors.Classic)]
    public void TheRooms_KeepTheViewColors(Map2DColors look)
        => StaUiThread.Run(() =>
        {
            foreach (ColorScheme scheme in new[] { ColorScheme.Default, ColorScheme.Gray, ColorScheme.Pastel, ColorScheme.Dark })
            {
                Map2DPalette palette = Map2DPalette.Create(look, scheme, s_dark);

                foreach ((Vector4 color, SolidColorBrush brush) in new[]
                {
                    (scheme.ColorFloor, palette.Room), (scheme.Color2DRoomsBelow, palette.RoomBelow), (scheme.Color2DRoomsAbove, palette.RoomAbove),
                    (scheme.ColorSelection, palette.RoomSelected), (scheme.Color2DRoomsMoved, palette.RoomMoved), (scheme.ColorFloor, palette.BarRoom), (scheme.ColorWall, palette.BarWall)
                })
                {
                    // The two conversions to bytes that the map has always had round differently.
                    Assert.AreEqual(color.X * 255.0f, brush.Color.R, 1.0f);
                    Assert.AreEqual(color.Y * 255.0f, brush.Color.G, 1.0f);
                    Assert.AreEqual(color.Z * 255.0f, brush.Color.B, 1.0f);
                }
            }
        });

    [TestMethod]
    public void TheClassicLook_KeepsTheColorsOfTheClassicEditor()
        => StaUiThread.Run(() =>
        {
            Map2DPalette palette = Map2DPalette.Create(Map2DColors.Classic, ColorScheme.Default, s_dark);

            Assert.AreEqual(Colors.White, palette.Sheet.Color);
            Assert.AreEqual(Color.FromArgb(178, 255, 255, 255), palette.SheetVeil.Color);
            Assert.AreEqual(Colors.LightGray, palette.GridLine.Color);
            Assert.AreEqual(Colors.LightGray, palette.TenthGridLine.Color);
            Assert.AreEqual(3.0, palette.TenthGridLineThickness);
            Assert.AreEqual(Color.FromArgb(178, 0, 190, 190), palette.Room.Color);
            Assert.AreEqual(Color.FromArgb(178, 85, 85, 85), palette.RoomBelow.Color);
            Assert.AreEqual(Color.FromArgb(120, 50, 50, 200), palette.RoomAbove.Color);
            Assert.AreEqual(Color.FromArgb(178, 255, 0, 0), palette.RoomSelected.Color);
            Assert.AreEqual(Color.FromArgb(71, 230, 230, 20), palette.RoomMoved.Color);
            Assert.AreEqual(Colors.Black, palette.RoomOutline.Color);
            Assert.AreEqual(Color.FromArgb(220, 7, 70, 70), ColorOf(palette.RoomPortal.PenAt(1.0)));
            Assert.AreEqual(Color.FromArgb(50, 20, 20, 190), palette.SelectionArea.Color);
            Assert.AreEqual(Color.FromArgb(200, 20, 20, 190), ColorOf(palette.SelectionAreaOutline));
            Assert.AreEqual(Color.FromRgb(245, 245, 245), palette.BarFace.Color);
            Assert.AreEqual(Color.FromArgb(245, 80, 80, 80), palette.BarOutline.Color);
            Assert.AreEqual(Color.FromArgb(245, 80, 80, 80), palette.Number.Color);
            Assert.AreEqual(Color.FromRgb(220, 220, 220), ColorOf(palette.HeightLine));
            Assert.AreEqual(Color.FromRgb(200, 200, 200), palette.HeightMark.Color);
            Assert.AreEqual(Color.FromArgb(220, 40, 0, 120), ColorOf(palette.RangeLimit));
            Assert.AreEqual(Color.FromArgb(40, 40, 0, 120), palette.Range.Color);
            Assert.AreEqual(Color.FromArgb(180, 240, 240, 240), palette.OutsideRangeVeil.Color);

            foreach (Color color in Map2DPalette.ProbeColors)
            {
                Map2DProbeColors probe = palette.GetProbe(color);

                Assert.AreEqual(ColorOf(probe.Ring), probe.Text.Color, "The number over the bar has the color of the ring.");
                Assert.AreEqual(Color.FromArgb(60, color.R, color.G, color.B), probe.Range.Color);
            }
        });

    // The texts have 4.5:1 and the lines 3:1 to what is behind them, and the grid stays quiet.
    private static void AssertReadable(Map2DPalette palette, string name)
    {
        Color sheet = palette.Sheet.Color;
        Color face = palette.BarFace.Color;

        AssertContrast(palette.Number.Color, sheet, Map2DPalette.TextContrast, "number");
        AssertContrast(ColorOf(palette.RangeLimit), sheet, Map2DPalette.TextContrast, "range limit");
        AssertContrast(palette.RoomOutline.Color, sheet, Map2DPalette.LineContrast, "outline");
        AssertContrast(ColorOf(palette.RoomPortal.PenAt(1.0)), sheet, Map2DPalette.LineContrast, "portal");
        AssertContrast(ColorOf(palette.SelectionAreaOutline), sheet, Map2DPalette.LineContrast, "selection area");
        AssertContrast(palette.BarOutline.Color, face, Map2DPalette.LineContrast, "bar outline");
        AssertContrast(ColorOf(palette.BarPortal.PenAt(1.0)), face, Map2DPalette.LineContrast, "bar portal");

        foreach (Color color in Map2DPalette.ProbeColors)
        {
            Map2DProbeColors probe = palette.GetProbe(color);

            // The orange probe of the classic look has always been paler than a text.
            double least = palette.TenthGridLineThickness == 3.0 && color == Colors.DarkOrange ? 2.0 : Map2DPalette.TextContrast;

            AssertContrast(probe.Text.Color, sheet, least, "probe over the bar");

            if (least == Map2DPalette.TextContrast && palette.TenthGridLineThickness == 1.0)
                AssertContrast(ColorOf(probe.Ring), probe.Face.Color, least, "probe");
        }

        double grid = ColorContrast.GetRatio(palette.GridLine.Color, sheet);

        Assert.IsTrue(grid is > 1.0 and <= 2.0, $"{name}: the grid is {grid:0.00}:1.");
        Assert.IsTrue(ColorContrast.GetRatio(palette.TenthGridLine.Color, sheet) >= grid, $"{name}: the tenth line.");

        void AssertContrast(Color color, Color ground, double least, string part)
        {
            double contrast = ColorContrast.GetRatio(Over(color, ground), ground);

            Assert.IsTrue(contrast >= least, $"{name}: the {part} is {contrast:0.00}:1 and needs {least}:1.");
        }
    }

    // Each kind of room differs from the sheet and from the other kinds in its lightness, not only in its color.
    private static void AssertRoomsStandOut(Map2DPalette palette, string name)
    {
        Color sheet = palette.Sheet.Color;
        (string Kind, Color Seen)[] seen =
        [
            ("sheet", sheet), ("room", Over(palette.Room.Color, sheet)), ("below", Over(palette.RoomBelow.Color, sheet)), ("above", Over(palette.RoomAbove.Color, sheet)),
            ("selected", Over(palette.RoomSelected.Color, sheet)), ("moved", Over(palette.RoomMoved.Color, sheet))
        ];

        // On a light sheet the default view colors lie closer together than on a dark one, in the classic look too.
        double least = ColorContrast.GetLuminance(sheet) < 0.18 ? 1.2 : 1.05;

        for (int i = 0; i < seen.Length; i++)
        {
            for (int j = i + 1; j < seen.Length; j++)
            {
                double contrast = ColorContrast.GetRatio(seen[i].Seen, seen[j].Seen);

                Assert.IsTrue(contrast >= least, $"{name}: {seen[i].Kind} and {seen[j].Kind} are {contrast:0.00}:1.");
            }
        }
    }

    private static ColorScheme WithBackground(Vector4 background)
    {
        ColorScheme scheme = ColorSchemeFields.Copy(ColorScheme.Default);

        scheme.Color2DBackground = background;

        return scheme;
    }

    private static Color ColorOf(Pen pen)
        => ((SolidColorBrush)pen.Brush).Color;

    private static Color Over(Color color, Color ground)
        => ThemeResolver.ComposeOver(color, ground);
}
