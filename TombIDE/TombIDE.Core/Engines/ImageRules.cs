using System;
using System.Collections.Generic;
using System.Linq;

namespace TombIDE.Core.Engines;

/// <summary>
/// What a game does with the transparency of a picture.
/// </summary>
public enum AlphaRule
{
	/// <summary>The picture may have any transparency, or none.</summary>
	Any,

	/// <summary>The game does not blend: a pixel is either transparent or opaque, so a picture with other alpha values needs the fix that rounds them.</summary>
	Binary
}

/// <summary>
/// The file type that a picture is converted to when the user's file is not one that the game reads for the slot.
/// </summary>
public enum ImageConversion
{
	/// <summary>A PNG file.</summary>
	Png,

	/// <summary>A 24-bit BMP file.</summary>
	Bitmap24
}

/// <summary>
/// What a game accepts for a picture: the file types, the sizes, the transparency. A picture that the game reads as it is is copied; any other picture that the page can read is
/// converted without asking (plan step 8.2a, rule U05).
/// </summary>
public sealed record ImageRules
{
	/// <summary>The extensions (with the dot, lower case) of the files that the game reads for the slot, which a picture is copied as: <c>.png</c>.</summary>
	public IReadOnlyList<string> NativeExtensions { get; init; } = [];

	/// <summary>The extensions of the files that the user may choose for the slot (the filter of the file dialog); the ones that are not native are converted.</summary>
	public required IReadOnlyList<string> AcceptedExtensions { get; init; }

	/// <summary>What a picture that is not native is converted to; <see langword="null"/> when the slot stores the picture in another way (a logo that goes into a package).</summary>
	public ImageConversion? ConvertTo { get; init; }

	/// <summary>The depth in bits of a BMP file that the game reads (<c>24</c>); a BMP of another depth is converted. <see langword="null"/> when the depth does not matter.</summary>
	public int? BitmapDepth { get; init; }

	/// <summary>The sizes that the game accepts; an empty list when any size is accepted.</summary>
	public IReadOnlyList<ImageSize> AllowedSizes { get; init; } = [];

	/// <summary>What the game does with transparency.</summary>
	public AlphaRule Alpha { get; init; } = AlphaRule.Any;

	/// <summary>Whether the game takes black (<c>#000000</c>) as transparent, so a picture with near-black colours gets the note that says so.</summary>
	public bool BlackIsTransparent { get; init; }

	/// <summary>
	/// Whether the page offers to crop a picture of another shape to the size (the splash screen), besides fitting it with bars. A logo is only ever fitted.
	/// </summary>
	public bool OffersFill { get; init; }

	/// <summary>
	/// Whether a file extension is one of the files that the game reads for the slot (<c>.jpg</c> and <c>.jpeg</c> are the same type).
	/// </summary>
	/// <param name="extension">The extension with the dot.</param>
	/// <returns><see langword="true"/> when a file of that type is copied as it is.</returns>
	public bool IsNative(string extension)
		=> NativeExtensions.Any(native => string.Equals(Canonical(native), Canonical(extension), StringComparison.OrdinalIgnoreCase));

	private static string Canonical(string extension)
		=> string.Equals(extension, ".jpeg", StringComparison.OrdinalIgnoreCase) ? ".jpg" : extension;

	/// <summary>
	/// Whether a size is one that the game accepts.
	/// </summary>
	/// <param name="width">The width in pixels.</param>
	/// <param name="height">The height in pixels.</param>
	/// <returns><see langword="true"/> when the slot accepts any size, or this one.</returns>
	public bool AllowsSize(int width, int height)
		=> AllowedSizes.Count == 0 || AllowedSizes.Contains(new ImageSize(width, height));
}
