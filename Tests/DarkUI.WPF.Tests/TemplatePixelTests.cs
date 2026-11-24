using System.Windows.Media;
using DarkUI.WPF.Tests.Infrastructure;

namespace DarkUI.WPF.Tests;

/// <summary>
/// The pixels of every primitive in every state it draws, on every theme (plan, section 3.3), compared with a committed image at
/// tolerance 0. The content is text-free, so the images do not depend on the font rasterization of the machine. Dark must not change at
/// all during the refactor; the other three themes are regenerated only in the steps that the plan lists (3a for Classic, 3b for all
/// three).
/// </summary>
[TestClass]
public class TemplatePixelTests
{
    // States that are declared but draw nothing, with the cause. Each stays in the golden, so the fix of the cause shows up as a pixel change.
    private static readonly Dictionary<string, string> s_knownInertStates = new(StringComparer.Ordinal)
    {
        ["ColorPickerButton/Focused"] = "The focus trigger reads Brush_Border_Focused, which no palette defines (see KeyExistenceTests), so the focused border never draws.",
    };

    [DataTestMethod]
    [DataRow(Theme.Dark)]
    [DataRow(Theme.Black)]
    [DataRow(Theme.Light)]
    [DataRow(Theme.WinRoomEdit)]
    public void EveryPrimitiveAndState_DrawsTheCommittedPixels(Theme theme)
    {
        DarkUiTestHost.WithTheme(theme, () =>
        {
            PixelSheet sheet = PixelSheet.Draw();

            GoldenFiles.AssertImage($"pixels/{theme}.png", sheet.Image, nameof(TemplatePixelTests), sheet.Describe);
        });
    }

    [TestMethod]
    public void EveryDeclaredState_DrawsSomethingDifferentFromNormal()
    {
        // A state that is forced without an effect would make its cell of the golden a copy of the normal one, and a regression in that state
        // could never fail. Each declared state must therefore change the pixels, on at least one theme.
        var inert = new List<string>();

        foreach (Primitive primitive in PixelSheet.Drawn)
        {
            foreach (PrimitiveState state in primitive.States)
            {
                bool changed = false;

                foreach (Theme theme in DarkUiTestHost.Themes)
                {
                    DarkUiTestHost.WithTheme(theme, () =>
                    {
                        byte[] normal = ImageFiles.ReadPixels(PixelSheet.DrawCell(primitive, PrimitiveState.Normal));
                        byte[] forced = ImageFiles.ReadPixels(PixelSheet.DrawCell(primitive, state));

                        changed |= !normal.AsSpan().SequenceEqual(forced);
                    });
                }

                if (!changed)
                    inert.Add($"{primitive.Name}/{state}");
            }
        }

        string[] unexpected = [.. inert.Where(state => !s_knownInertStates.ContainsKey(state))];
        string[] stale = [.. s_knownInertStates.Keys.Where(state => !inert.Contains(state))];

        Assert.AreEqual(0, unexpected.Length, "These states draw the same pixels as the normal state on every theme, so the golden cannot protect them: " + string.Join(", ", unexpected));
        Assert.AreEqual(0, stale.Length, "These known inert states draw something now; remove them from s_knownInertStates and regenerate the golden on purpose: " + string.Join(", ", stale));
    }

    [TestMethod]
    public void ThePixelContent_IsTextFree_AndTheCellsFitTheColumns()
    {
        foreach (Primitive primitive in PixelSheet.Drawn)
        {
            Assert.IsTrue(primitive.PixelContent is ContentKind.Empty or ContentKind.Rectangle, $"{primitive.Name} draws text or an icon bitmap in the pixel golden.");
            Assert.IsTrue(primitive.Contents.Contains(primitive.PixelContent), $"{primitive.Name} does not list its pixel content among its contents.");
            Assert.IsTrue(primitive.Cell.Width <= PixelSheet.ColumnWidth, $"The cell of {primitive.Name} is wider than a column.");
        }
    }

    [TestMethod]
    public void TheSheet_HoldsTheCellsThatThePlanListsForTheGolden()
    {
        // Section 4, phase 0 result, names these counts. A primitive or a state that is added or dropped changes them, and the plan text with them.
        Primitive[] drawn = [.. PixelSheet.Drawn];

        Assert.AreEqual(44, drawn.Length, "primitives drawn");
        Assert.AreEqual(45, PrimitiveCatalog.All.Count, "primitives listed");
        Assert.AreEqual(123, drawn.Sum(static primitive => 1 + primitive.States.Length), "cells per theme");
    }

    [TestMethod]
    public void TheHost_RendersAt96Dpi()
    {
        // The sizes and the pixels assume 96 dpi. A process that is aware of the display scale would round every layout to another grid, and
        // the goldens would only pass on a machine at 100 percent.
        DarkUiTestHost.Run(() =>
        {
            var dpi = VisualTreeHelper.GetDpi(new DrawingVisual());

            Assert.AreEqual(1.0, dpi.DpiScaleX, 0.0001, "The test process is DPI-aware at a display scale other than 100 percent.");
            Assert.AreEqual(1.0, dpi.DpiScaleY, 0.0001, "The test process is DPI-aware at a display scale other than 100 percent.");
        });
    }
}
