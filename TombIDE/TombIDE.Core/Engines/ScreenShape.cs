using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace TombIDE.Core.Engines;

/// <summary>
/// The shape of a screen or of a picture: the ratio of its width to its height, as people name it (<c>16:9</c>). The Game page previews a full-screen picture on one shape; the games
/// that keep a picture in its shape (TRX) look for a version of the picture in a folder that is named after a shape (<c>4x3</c>).
/// </summary>
/// <param name="Width">The width part of the ratio.</param>
/// <param name="Height">The height part of the ratio.</param>
public readonly record struct ScreenShape(int Width, int Height)
{
	/// <summary>The shape of the screens of old displays.</summary>
	public static readonly ScreenShape FourByThree = new(4, 3);

	/// <summary>The shape of many laptop screens.</summary>
	public static readonly ScreenShape SixteenByTen = new(16, 10);

	/// <summary>The shape of most screens, and the shape that the game counts a picture of its own as.</summary>
	public static readonly ScreenShape SixteenByNine = new(16, 9);

	/// <summary>The shape of ultra-wide screens.</summary>
	public static readonly ScreenShape TwentyOneByNine = new(21, 9);

	/// <summary>The shapes that the Game page offers for the preview, narrowest first.</summary>
	public static readonly IReadOnlyList<ScreenShape> Standard = [FourByThree, SixteenByTen, SixteenByNine, TwentyOneByNine];

	/// <summary>The width divided by the height.</summary>
	public double Ratio => (double)Width / Height;

	/// <summary>The name that people use: <c>16:9</c>.</summary>
	public string Name => Width.ToString(CultureInfo.InvariantCulture) + ":" + Height.ToString(CultureInfo.InvariantCulture);

	/// <summary>The name of the folder that holds the pictures made for this shape: <c>16x9</c>.</summary>
	public string FolderName => Width.ToString(CultureInfo.InvariantCulture) + "x" + Height.ToString(CultureInfo.InvariantCulture);

	/// <inheritdoc/>
	public override string ToString()
		=> Name;

	/// <summary>
	/// Reads a shape from the name of a folder (<c>4x3</c>, <c>16x10</c>), the way the game does: two whole numbers above zero with an <c>x</c> between them.
	/// </summary>
	/// <param name="folderName">The name of the folder.</param>
	/// <param name="shape">The shape, when the name is one.</param>
	/// <returns><see langword="true"/> when the name is a shape.</returns>
	public static bool TryParseFolder(string folderName, [NotNullWhen(true)] out ScreenShape? shape)
	{
		shape = null;

		int separator = folderName.IndexOfAny(['x', 'X']);

		if (separator <= 0 || separator == folderName.Length - 1)
			return false;

		if (!int.TryParse(folderName.AsSpan(0, separator), NumberStyles.None, CultureInfo.InvariantCulture, out int width)
			|| !int.TryParse(folderName.AsSpan(separator + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int height)
			|| width <= 0
			|| height <= 0)
		{
			return false;
		}

		shape = new ScreenShape(width, height);

		return true;
	}
}

/// <summary>
/// A size of a picture in pixels.
/// </summary>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
public readonly record struct ImageSize(int Width, int Height)
{
	/// <inheritdoc/>
	public override string ToString()
		=> Width.ToString(CultureInfo.InvariantCulture) + " x " + Height.ToString(CultureInfo.InvariantCulture);
}
