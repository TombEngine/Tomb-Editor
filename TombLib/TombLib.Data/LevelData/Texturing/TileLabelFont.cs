#nullable enable

using System.Globalization;
using TombLib.Utils;

namespace TombLib.LevelData.Texturing;

/// <summary>
/// A pixel font of the ten digits, three pixels wide and five high, which writes the indexes on a contact sheet without a font library.
/// </summary>
internal static class TileLabelFont
{
    /// <summary>The width of a digit, in font pixels, without the space after it.</summary>
    public const int DigitWidth = 3;

    /// <summary>The height of a digit, in font pixels.</summary>
    public const int DigitHeight = 5;

    // Each digit is fifteen bits, row by row from the top, the left pixel of a row first (the highest bit).
    private static readonly int[] s_digits =
    [
        0b111_101_101_101_111,
        0b010_110_010_010_111,
        0b111_001_111_100_111,
        0b111_001_111_001_111,
        0b101_101_111_001_001,
        0b111_100_111_001_111,
        0b111_100_111_101_111,
        0b111_001_001_001_001,
        0b111_101_111_101_111,
        0b111_101_111_001_111
    ];

    /// <summary>
    /// Gets the width of a number as the font writes it, with one font pixel between the digits.
    /// </summary>
    /// <param name="number">The number, not negative.</param>
    /// <param name="scale">The size of a font pixel, in pixels.</param>
    /// <returns>The width, in pixels.</returns>
    public static int MeasureWidth(int number, int scale)
    {
        int digits = number.ToString(CultureInfo.InvariantCulture).Length;

        return (digits * (DigitWidth + 1) - 1) * scale;
    }

    /// <summary>
    /// Writes a number into an image. Pixels outside the image are left out.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <param name="number">The number, not negative.</param>
    /// <param name="left">The left edge of the first digit.</param>
    /// <param name="top">The top edge of the digits.</param>
    /// <param name="scale">The size of a font pixel, in pixels.</param>
    /// <param name="color">The color of the digits.</param>
    public static void Write(ImageC image, int number, int left, int top, int scale, ColorC color)
    {
        string text = number.ToString(CultureInfo.InvariantCulture);

        for (int position = 0; position < text.Length; position++)
        {
            int glyph = s_digits[text[position] - '0'];
            int glyphLeft = left + position * (DigitWidth + 1) * scale;

            for (int row = 0; row < DigitHeight; row++)
            {
                for (int column = 0; column < DigitWidth; column++)
                {
                    int bit = (DigitHeight - 1 - row) * DigitWidth + (DigitWidth - 1 - column);

                    if ((glyph >> bit & 1) != 0)
                        FillSquare(image, glyphLeft + column * scale, top + row * scale, scale, color);
                }
            }
        }
    }

    private static void FillSquare(ImageC image, int left, int top, int size, ColorC color)
    {
        for (int y = top; y < top + size; y++)
        {
            for (int x = left; x < left + size; x++)
            {
                if (x >= 0 && y >= 0 && x < image.Width && y < image.Height)
                    image.SetPixel(x, y, color);
            }
        }
    }
}
