using Nickelony.Toolkit.NativeIcons;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombIDE.Core.Engines;

namespace TombIDE.Core.Game;

/// <summary>
/// What a picture is checked against beyond the rules of its slot: the shape that a version is made for, and the types of the files that a picture has to agree with.
/// </summary>
/// <param name="VersionShape">The shape of the folder that the picture is a version for, or <see langword="null"/> for the picture of the slot itself.</param>
/// <param name="MainExtension">For a version: the extension of the file of the picture itself, which the version has to share (a version has the file name of the picture).</param>
/// <param name="VersionExtensions">For the picture itself: the extensions of the versions that it has, which follow the picture to its new type.</param>
public sealed record ImageCheckContext(ScreenShape? VersionShape = null, string? MainExtension = null, IReadOnlyList<string>? VersionExtensions = null)
{
	/// <summary>No context: the picture of the slot, which has no versions.</summary>
	public static readonly ImageCheckContext None = new();
}

/// <summary>
/// A picture file made ready to be written: its bytes and the extension of the file.
/// </summary>
/// <param name="Extension">The extension with the dot, lower case.</param>
/// <param name="Bytes">The content of the file.</param>
/// <param name="IsCopy">Whether the bytes are the file of the user as it is.</param>
public sealed record ImageOutput(string Extension, byte[] Bytes, bool IsCopy);

/// <summary>
/// A picture that the user chose for a slot, checked before anything is written (plan step 8.2b, rules U05). A picture that has no problem is written as it is (or converted to the type
/// that the game reads); a picture that has problems waits, "not used yet", with the fixes that are offered. The user's file is never changed: a fix makes a new candidate, and what
/// is written is rendered from it.
/// </summary>
public sealed class ImageCandidate
{
	private static readonly ImageFixKind[] s_pixelFixes = [ImageFixKind.Fit, ImageFixKind.Fill, ImageFixKind.Resize, ImageFixKind.RoundAlpha, ImageFixKind.CropToShape];

	private readonly ReadOnlyMemory<byte> _sourceBytes;
	private readonly string _sourceExtension;
	private readonly int _pixelFixCount;

	private ImageCandidate(ImageSlot slot, string sourceName, ReadOnlyMemory<byte> sourceBytes, DecodedImage? source, RasterImage? pixels, ImageCheckContext context, IReadOnlyList<ImageFixKind> applied, bool unreadable)
	{
		Slot = slot;
		SourceName = sourceName;
		Context = context;
		AppliedFixes = applied;
		Source = source;
		Pixels = pixels;

		_sourceBytes = sourceBytes;
		_sourceExtension = SourceExtensionOf(source, sourceName);
		_pixelFixCount = applied.Count(static fix => s_pixelFixes.Contains(fix));

		if (unreadable || source is null || pixels is null)
		{
			Problems = [new ImageProblem(ImageProblemKind.Unreadable, [])];
			Notes = [];

			return;
		}

		Info = ImageInspector.Inspect(source);
		Problems = ImageChecker.Check(slot, source.Format, source.BitsPerPixel, _sourceExtension, pixels, context, applied);
		Notes = ImageChecker.Notes(slot, Info);
	}

	/// <summary>The slot that the picture is for.</summary>
	public ImageSlot Slot { get; }

	/// <summary>The name of the file of the user (for the status line).</summary>
	public string SourceName { get; }

	/// <summary>What the picture is checked against besides its slot.</summary>
	public ImageCheckContext Context { get; }

	/// <summary>The picture as the file of the user holds it, or <see langword="null"/> when the file cannot be read.</summary>
	public DecodedImage? Source { get; }

	/// <summary>The pixels as they are written: the picture with the fixes that were applied. <see langword="null"/> when the file cannot be read.</summary>
	public RasterImage? Pixels { get; }

	/// <summary>What was found out about the picture as the file holds it, or <see langword="null"/> when the file cannot be read.</summary>
	public ImageInfo? Info { get; }

	/// <summary>What is wrong with the picture as it would be written.</summary>
	public IReadOnlyList<ImageProblem> Problems { get; }

	/// <summary>The remarks about the picture that are not problems.</summary>
	public IReadOnlyList<ImageNote> Notes { get; }

	/// <summary>The fixes that were applied, in order.</summary>
	public IReadOnlyList<ImageFixKind> AppliedFixes { get; }

	/// <summary>Whether the file of the user cannot be read as a picture.</summary>
	public bool IsUnreadable => Source is null;

	/// <summary>Whether the picture can be written as it is (it is readable and has no problem).</summary>
	public bool IsReady => Source is not null && Problems.Count == 0;

	/// <summary>Whether the picture, its versions and the name in the script are saved as PNG files.</summary>
	public bool SavesBothAsPng => AppliedFixes.Contains(ImageFixKind.SaveBothAsPng);

	/// <summary>Whether a pixel of the picture was changed by a fix.</summary>
	public bool PixelsChanged => _pixelFixCount > 0;

	/// <summary>
	/// Makes the candidate of a file of the user.
	/// </summary>
	/// <param name="slot">The slot.</param>
	/// <param name="sourceName">The name of the file, for the status line and for the type of a JPEG file (<c>.jpg</c> or <c>.jpeg</c>).</param>
	/// <param name="bytes">The content of the file.</param>
	/// <param name="decoder">Reads the picture.</param>
	/// <param name="context">What the picture is checked against besides the slot.</param>
	/// <returns>The candidate; one that is unreadable when the file is not a picture.</returns>
	public static ImageCandidate Create(ImageSlot slot, string sourceName, ReadOnlyMemory<byte> bytes, IImageDecoder decoder, ImageCheckContext? context = null)
	{
		ImageCheckContext checkContext = context ?? ImageCheckContext.None;

		DecodedImage decoded;

		try
		{
			decoded = decoder.Decode(bytes);
		}
		catch (InvalidDataException)
		{
			return new ImageCandidate(slot, sourceName, bytes, null, null, checkContext, [], unreadable: true);
		}

		// A game that takes black as transparent: a picture with a black background is drawn without it, so the working copy is the picture as the game shows it.
		RasterImage pixels = slot.Rules.BlackIsTransparent && decoded.Format == ImageFileFormat.Bitmap ? ImageFixes.BlackToTransparent(decoded.Pixels) : decoded.Pixels;

		return new ImageCandidate(slot, sourceName, bytes, decoded, pixels, checkContext, [], unreadable: false);
	}

	/// <summary>
	/// Applies a fix.
	/// </summary>
	/// <param name="fix">The fix, which has to be one that a problem of the candidate offers.</param>
	/// <returns>The candidate with the fix applied and its problems checked again.</returns>
	/// <exception cref="InvalidOperationException">The candidate cannot be read, or the fix is not one that applies.</exception>
	public ImageCandidate ApplyFix(ImageFixKind fix)
	{
		if (Source is null || Pixels is null)
			throw new InvalidOperationException("A picture that cannot be read has no fix.");

		ImageProblem? problem = Problems.FirstOrDefault(candidate => candidate.Fixes.Contains(fix)) ?? throw new InvalidOperationException("The fix " + fix + " is not offered for this picture.");

		RasterImage fixedPixels = fix switch
		{
			ImageFixKind.Fit or ImageFixKind.Fill or ImageFixKind.Resize => ApplySizeFix(fix, problem, Pixels, Slot.Rules.BlackIsTransparent),
			ImageFixKind.RoundAlpha => ImageFixes.RoundAlpha(Pixels),
			ImageFixKind.CropToShape => ImageFixes.CropToShape(Pixels, problem.Shape ?? throw new InvalidOperationException("The version has no shape.")),
			_ => Pixels
		};

		return new ImageCandidate(Slot, SourceName, _sourceBytes, Source, fixedPixels, Context, [.. AppliedFixes, fix], unreadable: false);
	}

	/// <summary>
	/// Applies the first fix of every problem ("Fix Both and Use"). A problem that has no fix stays.
	/// </summary>
	/// <returns>The candidate with the fixes applied; the same candidate when no problem has a fix.</returns>
	public ImageCandidate ApplyDefaultFixes()
	{
		ImageCandidate candidate = this;

		// A fix can change what the other problems are (a fit changes the size that a crop works on), so the problems are read again after each fix.
		for (int round = 0; round < 8; round++)
		{
			ImageProblem? next = candidate.Problems.FirstOrDefault(static problem => problem.HasFix);

			if (next is null)
				break;

			candidate = candidate.ApplyFix(next.Fixes[0]);
		}

		return candidate;
	}

	/// <summary>
	/// Makes the file to write: the file of the user as it is when the game reads its type and no pixel was changed, otherwise a PNG or a 24-bit bitmap.
	/// </summary>
	/// <param name="requiredExtension">
	/// The extension that the file must have (a file of a fixed name, or a version, which has the file name of the picture); <see langword="null"/> when the slot takes the type that
	/// fits the picture.
	/// </param>
	/// <returns>The file.</returns>
	/// <exception cref="InvalidOperationException">The candidate cannot be read, or the required type is one that is never written (the file of the user is of that type, and a fix changed it).</exception>
	public ImageOutput Render(string? requiredExtension = null)
	{
		if (Source is null || Pixels is null)
			throw new InvalidOperationException("A picture that cannot be read cannot be written.");

		string? required = SavesBothAsPng ? ".png" : requiredExtension?.ToLowerInvariant();
		bool isNative = _pixelFixCount == 0 && IsNative(Source);

		if (isNative && (required is null || SameType(required, _sourceExtension)))
			return new ImageOutput(_sourceExtension, _sourceBytes.ToArray(), IsCopy: true);

		string extension = required ?? (isNative ? _sourceExtension : ConversionExtension(Slot.Rules.ConvertTo));

		return extension switch
		{
			".png" => new ImageOutput(".png", ImageEncoder.EncodePng(Pixels), IsCopy: false),
			".bmp" => new ImageOutput(".bmp", ImageEncoder.EncodeBitmap24(Pixels), IsCopy: false),
			_ => throw new InvalidOperationException("A picture is never written as " + extension + "; the file of the user is copied as it is or saved as a PNG.")
		};
	}

	/// <summary>
	/// Makes the raw picture that the logo of the classic engines is stored as: three bytes (red, green, blue) for each pixel, a transparent pixel black, and an opaque pixel that is
	/// black made <c>#010101</c>, because black is the transparent colour.
	/// </summary>
	/// <returns>The raw image.</returns>
	/// <exception cref="InvalidOperationException">The candidate cannot be read, or its size is not the size of the logo.</exception>
	public byte[] RenderRaw()
	{
		if (Pixels is null)
			throw new InvalidOperationException("A picture that cannot be read cannot be written.");

		return UkLogoPak.PixelsToRaw(Pixels);
	}

	private bool IsNative(DecodedImage source)
	{
		if (source.Format == ImageFileFormat.Other || !Slot.Rules.IsNative(_sourceExtension))
			return false;

		return source.Format != ImageFileFormat.Bitmap || Slot.Rules.BitmapDepth is not { } depth || source.BitsPerPixel == depth;
	}

	private static RasterImage ApplySizeFix(ImageFixKind fix, ImageProblem problem, RasterImage pixels, bool transparentFill)
	{
		ImageSize target = problem.Target ?? throw new InvalidOperationException("The size problem has no target size.");

		return fix switch
		{
			ImageFixKind.Fit => ImageFixes.Fit(pixels, target.Width, target.Height, transparentFill),
			ImageFixKind.Resize => ImageFixes.Resize(pixels, target.Width, target.Height),
			_ => ImageFixes.Fill(pixels, target.Width, target.Height)
		};
	}

	private static bool SameType(string first, string second)
		=> string.Equals(Canonical(first), Canonical(second), StringComparison.OrdinalIgnoreCase);

	private static string Canonical(string extension)
		=> string.Equals(extension, ".jpeg", StringComparison.OrdinalIgnoreCase) ? ".jpg" : extension;

	private static string ConversionExtension(ImageConversion? conversion)
		=> conversion == ImageConversion.Bitmap24 ? ".bmp" : ".png";

	// The extension that the file of the user has, by what the file is, not by what it is called; a JPEG file keeps the spelling of its name.
	private static string SourceExtensionOf(DecodedImage? source, string sourceName)
	{
		if (source is null)
			return Path.GetExtension(sourceName).ToLowerInvariant();

		if (source.Format != ImageFileFormat.Jpeg)
			return source.Extension;

		return string.Equals(Path.GetExtension(sourceName), ".jpeg", StringComparison.OrdinalIgnoreCase) ? ".jpeg" : ".jpg";
	}
}
