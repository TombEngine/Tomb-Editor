using Nickelony.Toolkit.NativeIcons;

namespace TombIDE.Core.Game;

/// <summary>
/// The type of a picture file, as its first bytes say (not as its extension says).
/// </summary>
public enum ImageFileFormat
{
	/// <summary>A type that is not one of the others (the decoder may still read it).</summary>
	Other,

	/// <summary>A PNG file.</summary>
	Png,

	/// <summary>A Windows bitmap.</summary>
	Bitmap,

	/// <summary>A JPEG file.</summary>
	Jpeg,

	/// <summary>A WEBP file.</summary>
	Webp,

	/// <summary>A PCX file.</summary>
	Pcx,

	/// <summary>A TGA file; it is only read and always converted, never written or kept.</summary>
	Targa
}

/// <summary>
/// A picture that was read from a file: its pixels, and what its file said about it.
/// </summary>
/// <param name="Pixels">The pixels, red, green, blue and alpha with straight alpha, row by row from the top.</param>
/// <param name="Format">The type of the file.</param>
/// <param name="BitsPerPixel">The depth that the file stores (24 for a bitmap without alpha, 32 with it, 8 for a palette).</param>
/// <param name="FileHasAlpha">Whether the file stores transparency: an alpha channel, or a transparent colour.</param>
public sealed record DecodedImage(RasterImage Pixels, ImageFileFormat Format, int BitsPerPixel, bool FileHasAlpha)
{
	/// <summary>The width in pixels.</summary>
	public int Width => Pixels.Width;

	/// <summary>The height in pixels.</summary>
	public int Height => Pixels.Height;

	/// <summary>The file extension (with the dot, lower case) that a file of the type has when the IDE writes one.</summary>
	public string Extension => Format switch
	{
		ImageFileFormat.Png => ".png",
		ImageFileFormat.Bitmap => ".bmp",
		ImageFileFormat.Jpeg => ".jpg",
		ImageFileFormat.Webp => ".webp",
		ImageFileFormat.Pcx => ".pcx",
		ImageFileFormat.Targa => ".tga",
		_ => string.Empty
	};
}
