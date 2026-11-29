using Nickelony.Toolkit.NativeIcons;
using System;
using System.Collections.Generic;
using System.Linq;
using TombIDE.Core.Engines;

namespace TombIDE.Core.Game;

/// <summary>
/// The checks that decide whether a picture can be used for a slot as it is, and which fixes it is offered (plan step 8.2b, rules U05 of the Game page design).
/// </summary>
internal static class ImageChecker
{
	// A version is "near" the shape of its folder when its ratio differs from the shape by less than this much.
	private const double VersionShapeTolerance = 0.03;

	/// <summary>
	/// Checks a picture as it would be written.
	/// </summary>
	/// <param name="slot">The slot.</param>
	/// <param name="format">The type of the file of the user.</param>
	/// <param name="bitsPerPixel">The depth that the file stores.</param>
	/// <param name="sourceExtension">The extension that a copy of the file would have.</param>
	/// <param name="pixels">The pixels as they would be written (with the fixes that were applied).</param>
	/// <param name="context">The shape and the types that the picture has to agree with.</param>
	/// <param name="applied">The fixes that were applied.</param>
	/// <returns>The problems.</returns>
	public static IReadOnlyList<ImageProblem> Check(ImageSlot slot, ImageFileFormat format, int bitsPerPixel, string sourceExtension, RasterImage pixels, ImageCheckContext context, IReadOnlyList<ImageFixKind> applied)
	{
		var problems = new List<ImageProblem>();
		ImageRules rules = slot.Rules;
		ImageInfo info = ImageInspector.Inspect(new DecodedImage(pixels, format, bitsPerPixel, FileHasAlpha: true));

		if (!rules.AllowsSize(pixels.Width, pixels.Height))
			problems.Add(SizeProblem(rules, pixels.Width, pixels.Height));

		if (rules.Alpha == AlphaRule.Binary && info.Alpha.HasPartial)
			problems.Add(new ImageProblem(ImageProblemKind.PartialAlpha, [ImageFixKind.RoundAlpha]));

		bool pixelsChanged = applied.Any(static fix => fix is ImageFixKind.Fit or ImageFixKind.Fill or ImageFixKind.Resize or ImageFixKind.RoundAlpha or ImageFixKind.CropToShape);
		bool savesBothAsPng = applied.Contains(ImageFixKind.SaveBothAsPng);

		if (context.VersionShape is { } shape)
		{
			if (Math.Abs(info.Ratio / shape.Ratio - 1d) > VersionShapeTolerance)
				problems.Add(new ImageProblem(ImageProblemKind.VersionShape, [ImageFixKind.CropToShape]) { Shape = shape, Actual = info.Size });

			if (!savesBothAsPng && context.MainExtension is { } main && !CanBeSavedAs(main, format, sourceExtension, rules, bitsPerPixel, pixelsChanged))
				problems.Add(new ImageProblem(ImageProblemKind.VersionFileName, [ImageFixKind.SaveBothAsPng]) { FileName = main, Shape = shape });
		}
		else if (!savesBothAsPng && context.VersionExtensions is { Count: > 0 } versions)
		{
			// The picture has versions, which have its file name: they follow it to its new type, which the page can only write when it is a PNG or a bitmap.
			string predicted = PredictExtension(format, sourceExtension, rules, bitsPerPixel, pixelsChanged);

			if (predicted is not (".png" or ".bmp") && versions.Any(version => !SameType(version, predicted)))
				problems.Add(new ImageProblem(ImageProblemKind.VersionFileName, [ImageFixKind.SaveBothAsPng]) { FileName = predicted });
		}

		return problems;
	}

	/// <summary>
	/// Finds the remarks about a picture.
	/// </summary>
	/// <param name="slot">The slot.</param>
	/// <param name="info">What the inspector found out about the picture as the file holds it.</param>
	/// <returns>The remarks.</returns>
	public static IReadOnlyList<ImageNote> Notes(ImageSlot slot, ImageInfo info)
		=> slot.Rules.BlackIsTransparent && info.Format == ImageFileFormat.Bitmap && info.BlackPixels + info.NearBlackPixels > 0 ? [ImageNote.BlackIsTransparent] : [];

	/// <summary>
	/// Checks a picture that is already in the project: only what is wrong with it as it is, without fixes (the user's own file is not changed).
	/// </summary>
	/// <param name="slot">The slot.</param>
	/// <param name="info">What the inspector found out about the picture.</param>
	/// <returns>The problems.</returns>
	public static IReadOnlyList<ImageProblem> CheckExisting(ImageSlot slot, ImageInfo info)
		=> slot.Rules.AllowsSize(info.Width, info.Height) ? [] : [new ImageProblem(ImageProblemKind.Size, []) { Actual = info.Size, Expected = slot.Rules.AllowedSizes }];

	private static ImageProblem SizeProblem(ImageRules rules, int width, int height)
	{
		ImageSize target = ChooseTarget(rules.AllowedSizes, width, height);
		double ratio = (double)width / height;
		bool sameShape = ImageFixes.IsSameShape(ratio, (double)target.Width / target.Height);
		bool larger = width > target.Width && height > target.Height;

		List<ImageFixKind> fixes = [];

		// A picture of the shape of one of several sizes is scaled to the largest one it has pixels for; a size that is the only one is the size that the picture is fitted into.
		if (sameShape && larger && rules.AllowedSizes.Count > 1)
		{
			fixes.Add(ImageFixKind.Resize);
		}
		else
		{
			fixes.Add(ImageFixKind.Fit);

			// The crop must not need more pixels than the picture has: it is offered when the cropped picture is at least as large as the size.
			if (rules.OffersFill && CropsToAtLeast(width, height, target))
				fixes.Add(ImageFixKind.Fill);
		}

		return new ImageProblem(ImageProblemKind.Size, fixes) { Actual = new ImageSize(width, height), Expected = rules.AllowedSizes, Target = target };
	}

	// The largest size that the picture is not smaller than; when it is smaller than all of them, the smallest.
	private static ImageSize ChooseTarget(IReadOnlyList<ImageSize> allowed, int width, int height)
	{
		ImageSize[] fitting = [.. allowed.Where(size => size.Width <= width && size.Height <= height).OrderByDescending(static size => size.Width)];

		return fitting.Length > 0 ? fitting[0] : allowed.OrderBy(static size => size.Width).First();
	}

	private static bool CropsToAtLeast(int width, int height, ImageSize target)
	{
		double targetRatio = (double)target.Width / target.Height;
		double ratio = (double)width / height;
		double croppedWidth = ratio > targetRatio ? height * targetRatio : width;
		double croppedHeight = ratio > targetRatio ? height : width / targetRatio;

		return croppedWidth >= target.Width && croppedHeight >= target.Height;
	}

	// The extension that a picture is written with when the slot does not say: a copy of the file when the game reads its type and no pixel changed, otherwise the type of the conversion.
	private static string PredictExtension(ImageFileFormat format, string sourceExtension, ImageRules rules, int bitsPerPixel, bool pixelsChanged)
	{
		bool native = !pixelsChanged && format != ImageFileFormat.Other && rules.IsNative(sourceExtension) && (format != ImageFileFormat.Bitmap || rules.BitmapDepth is not { } depth || bitsPerPixel == depth);

		if (native)
			return sourceExtension;

		return rules.ConvertTo == ImageConversion.Bitmap24 ? ".bmp" : ".png";
	}

	// Whether a version can be written as a file of the type of the picture: a PNG or a bitmap is made from the pixels, any other type only by copying a file that is of it already.
	private static bool CanBeSavedAs(string extension, ImageFileFormat format, string sourceExtension, ImageRules rules, int bitsPerPixel, bool pixelsChanged)
	{
		if (extension is ".png" or ".bmp")
			return true;

		string predicted = PredictExtension(format, sourceExtension, rules, bitsPerPixel, pixelsChanged);

		return SameType(extension, predicted) && !pixelsChanged;
	}

	private static bool SameType(string first, string second)
		=> string.Equals(Canonical(first), Canonical(second), StringComparison.OrdinalIgnoreCase);

	private static string Canonical(string extension)
		=> string.Equals(extension, ".jpeg", StringComparison.OrdinalIgnoreCase) ? ".jpg" : extension;
}
