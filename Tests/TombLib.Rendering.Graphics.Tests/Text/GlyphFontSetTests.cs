using SkiaSharp;
using TombLib.Rendering.Graphics.Text;

namespace TombLib.Rendering.Graphics.Tests.Text;

[TestClass]
public class GlyphFontSetTests
{
    private static readonly OverlayFont s_style = new(null, 40.0f, false);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void LettersStandOnOneBaselineInsideTheCharacterCell(bool bold)
    {
        using GlyphFontSet fonts = Create(s_style with { Bold = bold });
        SKRect capital = GetBounds(fonts, 'H'), small = GetBounds(fonts, 'x'), descender = GetBounds(fonts, 'p');

        Assert.AreEqual(capital.Bottom, small.Bottom, 0.1f);
        Assert.IsTrue(capital.Top < small.Top);
        Assert.IsTrue(descender.Bottom > small.Bottom);
        Assert.IsTrue(descender.Bottom <= s_style.PixelSize, $"The descender ends at {descender.Bottom}.");
        Assert.IsTrue(fonts.LineHeight >= s_style.PixelSize);
    }

    [TestMethod]
    public void WidthsAndAdvancesFollowTheSizeWithoutRounding()
    {
        using GlyphFontSet small = Create(s_style), large = Create(s_style with { PixelSize = 100.0f });

        using SKPath? smallOutline = small.GetOutline('R', out float smallAdvance);
        using SKPath? largeOutline = large.GetOutline('R', out float largeAdvance);

        Assert.IsNotNull(smallOutline);
        Assert.IsNotNull(largeOutline);
        Assert.AreEqual(2.5f, largeAdvance / smallAdvance, 1e-4f);
        Assert.AreEqual(2.5f, largeOutline.TightBounds.Width / smallOutline.TightBounds.Width, 1e-3f);
    }

    [TestMethod]
    [DataRow(11.0f)]
    [DataRow(16.0f)]
    [DataRow(24.0f)]
    public void SmallLettersStartAndEndOnWholePixels(float size)
    {
        using GlyphFontSet fonts = Create(s_style with { PixelSize = size });
        SKRect bounds = GetBounds(fonts, 'x');

        Assert.AreEqual(MathF.Round(bounds.Top), bounds.Top, 0.02f);
        Assert.AreEqual(MathF.Round(bounds.Bottom), bounds.Bottom, 0.02f);
    }

    [TestMethod]
    [DataRow(' ')]
    [DataRow('\u0007')]
    [DataRow('\u200D')]
    [DataRow('\uFEFF')]
    public void CharactersWithoutAShapeDrawNothing(char character)
    {
        using GlyphFontSet fonts = Create(s_style);

        Assert.IsNull(fonts.GetOutline(character, out float advance));
        Assert.IsTrue(advance >= 0.0f);
    }

    [TestMethod]
    public void AFontThatIsNotInstalledGivesTheDefaultFont()
    {
        using GlyphFontSet expected = Create(s_style), actual = Create(s_style with { Family = "Missing test font" });

        Assert.AreEqual(GetBounds(expected, 'g'), GetBounds(actual, 'g'));
    }

    // Room names can be Chinese, Japanese or Korean, which the usual fonts of a user interface do not cover.
    [TestMethod]
    public void ACharacterThatTheFontLacksComesFromAnotherFont()
    {
        const int Ideograph = 0x4E2D, Noncharacter = 0x10FFFF;
        string[] families = ["Microsoft YaHei", "MS Gothic", "SimSun", "Noto Sans CJK SC", "Noto Sans SC", "PingFang SC", "WenQuanYi Zen Hei"];

        if (!families.Any(family => HasGlyph(family, Ideograph)))
            Assert.Inconclusive("No font with Chinese characters is installed.");

        using GlyphFontSet fonts = Create(s_style);
        using SKPath? ideograph = fonts.GetOutline(Ideograph, out _);
        using SKPath? missing = fonts.GetOutline(Noncharacter, out _);

        Assert.IsNotNull(ideograph);
        Assert.AreNotEqual(missing?.ToSvgPathData(), ideograph.ToSvgPathData());
    }

    // SkiaSharp hands every caller the same typeface objects, so closing one 3D view must not take the font from another.
    [TestMethod]
    public void DisposingOneSetLeavesTheOthersUsable()
    {
        using GlyphFontSet kept = Create(s_style);
        SKRect expected = GetBounds(kept, 'g');

        Parallel.For(0, 16, _ =>
        {
            using GlyphFontSet other = Create(s_style);
            Assert.AreEqual(expected, GetBounds(other, 'g'));
        });

        Assert.AreEqual(expected, GetBounds(kept, 'g'));
    }

    private static GlyphFontSet Create(OverlayFont style)
        => GlyphFontSet.Create(style) ?? throw new AssertInconclusiveException("No font is installed.");

    private static bool HasGlyph(string family, int codepoint)
    {
        using GlyphFont? font = GlyphFont.Find(family, bold: false);
        return font is not null && font.FindGlyph(codepoint) != 0;
    }

    private static SKRect GetBounds(GlyphFontSet fonts, char character)
    {
        using SKPath? outline = fonts.GetOutline(character, out _);
        Assert.IsNotNull(outline);

        return outline.TightBounds;
    }
}
