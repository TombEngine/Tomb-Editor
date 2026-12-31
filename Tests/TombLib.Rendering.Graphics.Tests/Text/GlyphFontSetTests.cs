using SkiaSharp;
using System.Globalization;
using TombLib.Rendering.Graphics.Text;

namespace TombLib.Rendering.Graphics.Tests.Text;

[TestClass]
public class GlyphFontSetTests
{
    private static readonly OverlayFont s_style = new(null, 40.0f, false);

    private static readonly string[] s_eastAsianFamilies =
        ["Microsoft YaHei", "MS Gothic", "SimSun", "Noto Sans CJK SC", "Noto Sans SC", "PingFang SC", "WenQuanYi Zen Hei"];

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
        Assert.IsTrue(fonts.Ascent + capital.Top >= 0.0f, $"The capital starts at {capital.Top}, and the ascent is {fonts.Ascent}.");
        Assert.IsTrue(fonts.Ascent + descender.Bottom <= s_style.PixelSize, $"The descender ends at {descender.Bottom}, and the ascent is {fonts.Ascent}.");
        Assert.IsTrue(fonts.LineSpacing >= s_style.PixelSize - 1.0f);
    }

    [TestMethod]
    public void WidthsFollowTheSize_AndAdvancesAreWholePixels()
    {
        using GlyphFontSet small = Create(s_style), large = Create(s_style with { PixelSize = 100.0f });

        using SKPath? smallOutline = small.GetOutline('R', out int smallAdvance, out _);
        using SKPath? largeOutline = large.GetOutline('R', out int largeAdvance, out _);

        Assert.IsNotNull(smallOutline);
        Assert.IsNotNull(largeOutline);

        // The size is a whole number of pixels for each em, and an advance is a whole number of pixels.
        Assert.AreEqual(2.5f, largeOutline.TightBounds.Width / smallOutline.TightBounds.Width, 0.1f);
        Assert.AreEqual(2.5f, (float)largeAdvance / smallAdvance, 0.2f);
    }

    [TestMethod]
    [DataRow(11.0f)]
    [DataRow(16.0f)]
    [DataRow(23.0f)]
    [DataRow(24.0f)]
    public void LettersStartAndEndOnWholePixels(float size)
    {
        using GlyphFontSet fonts = Create(s_style with { PixelSize = size });

        foreach (char letter in "xozHOEdb")
        {
            SKRect bounds = GetBounds(fonts, letter);

            Assert.AreEqual(MathF.Round(bounds.Top), bounds.Top, 0.02f, $"The top of {letter}");
            Assert.AreEqual(0.0f, bounds.Bottom, 0.02f, $"The bottom of {letter}");
        }

        Assert.AreEqual(GetBounds(fonts, 'x').Top, GetBounds(fonts, 'o').Top, 0.02f, "A round letter is as high as a flat one.");
        Assert.AreEqual(GetBounds(fonts, 'H').Top, GetBounds(fonts, 'O').Top, 0.02f, "A round capital is as high as a flat one.");
    }

    // The names of objects are full of underscores, which nearly vanish when they lie across two rows.
    [TestMethod]
    [DataRow('_')]
    [DataRow('-')]
    [DataRow('.')]
    public void AFlatCharacterFillsWholePixelRows(char character)
    {
        for (int size = 10; size <= 32; size++)
        {
            using GlyphFontSet fonts = Create(s_style with { PixelSize = size });
            SKRect bounds = GetBounds(fonts, character);

            Assert.AreEqual(MathF.Round(bounds.Top), bounds.Top, 0.02f, $"The top at {size}");
            Assert.AreEqual(MathF.Round(bounds.Bottom), bounds.Bottom, 0.02f, $"The bottom at {size}");
            Assert.IsTrue(bounds.Height > 0.9f, $"The height at {size}");
        }
    }

    // A small letter with an ascender still has the height of its round part on a pixel row, as an x has.
    [TestMethod]
    public void EveryHeightOfALetterKeepsItsPlace()
    {
        using var outline = new SKPath();
        outline.AddRect(new SKRect(0.0f, -800.0f, 100.0f, 0.0f));
        outline.AddRect(new SKRect(100.0f, -520.0f, 200.0f, 0.0f));

        using SKPath aligned = new PixelRows(800.0f, 0.0f, 520.0f, 700.0f, 1000, 11).Align(outline);

        Assert.AreEqual(9.0f, -aligned.TightBounds.Top, 1e-3f);
        Assert.IsTrue(aligned.Points.Any(static point => MathF.Abs(point.Y + 6.0f) < 1e-3f), "520 units are 5.72 pixels, so the row is 6.");
    }

    [TestMethod]
    [DataRow(' ')]
    [DataRow('\u0007')]
    [DataRow('\u200D')]
    [DataRow('\uFEFF')]
    public void CharactersWithoutAShapeDrawNothing(char character)
    {
        using GlyphFontSet fonts = Create(s_style);

        Assert.IsNull(fonts.GetOutline(character, out int advance, out _));
        Assert.IsTrue(advance >= 0);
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

        if (!s_eastAsianFamilies.Any(static family => HasGlyph(family, Ideograph)))
            Assert.Inconclusive("No font with Chinese characters is installed.");

        using GlyphFontSet fonts = Create(s_style);
        using SKPath? ideograph = fonts.GetOutline(Ideograph, out _, out ushort primaryGlyph);
        using SKPath? missing = fonts.GetOutline(Noncharacter, out _, out _);

        Assert.IsNotNull(ideograph);
        Assert.AreEqual(0, primaryGlyph);
        Assert.AreNotEqual(missing?.ToSvgPathData(), ideograph.ToSvgPathData());
    }

    // Dense characters fill in at the size of the letters.
    [TestMethod]
    [DataRow(16.0f)]
    [DataRow(24.0f)]
    [DataRow(32.0f)]
    public void AnEastAsianCharacterIsLargerThanALetter_AndStaysInItsLine(float size)
    {
        const char Ideograph = '\u9A5A';
        using GlyphFontSet fonts = Create(s_style with { PixelSize = size, Bold = true });

        if (!s_eastAsianFamilies.Any(static family => HasGlyph(family, Ideograph)))
            Assert.Inconclusive("No font with East Asian characters is installed.");

        SKRect ideograph = GetBounds(fonts, Ideograph), capital = GetBounds(fonts, 'H');

        Assert.IsTrue(ideograph.Height > capital.Height * 1.2f, $"{ideograph.Height} against {capital.Height}");
        Assert.IsTrue(ideograph.Height <= fonts.LineSpacing, $"{ideograph.Height} in a line of {fonts.LineSpacing}");
        Assert.IsTrue(ideograph.Top >= -fonts.Ascent - 1.0f, $"The top is {ideograph.Top}, and the ascent is {fonts.Ascent}.");
    }

    [TestMethod]
    public void ASmallEastAsianCharacterIsBold_EvenWhereTheLettersAreNot()
    {
        const char Ideograph = '\u6C34';
        using GlyphFontSet regular = Create(s_style with { PixelSize = 16.0f }), bold = Create(s_style with { PixelSize = 16.0f, Bold = true });
        using GlyphFontSet largeRegular = Create(s_style), largeBold = Create(s_style with { Bold = true });

        if (GetPath(largeRegular, Ideograph) == GetPath(largeBold, Ideograph))
            Assert.Inconclusive("No font with bold East Asian characters is installed.");

        Assert.AreEqual(GetPath(bold, Ideograph), GetPath(regular, Ideograph));
        Assert.AreNotEqual(GetPath(bold, 'H'), GetPath(regular, 'H'));
    }

    [TestMethod]
    [DataRow("ja-JP", "Yu Gothic UI")]
    [DataRow("ko-KR", "Malgun Gothic")]
    [DataRow("zh-TW", "Microsoft JhengHei")]
    [DataRow("zh-CN", null)]
    [DataRow("pl-PL", null)]
    [DataRow("", null)]
    public void TheFontsOfTheLanguageOfTheSystemGoFirst(string culture, string? expected)
        => Assert.AreEqual(expected, GlyphFontSet.GetLanguageFallbacks(CultureInfo.GetCultureInfo(culture)).FirstOrDefault());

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

    private static string? GetPath(GlyphFontSet fonts, char character)
    {
        using SKPath? outline = fonts.GetOutline(character, out _, out _);
        return outline?.ToSvgPathData();
    }

    private static SKRect GetBounds(GlyphFontSet fonts, char character)
    {
        using SKPath? outline = fonts.GetOutline(character, out _, out _);
        Assert.IsNotNull(outline);

        return outline.TightBounds;
    }
}
