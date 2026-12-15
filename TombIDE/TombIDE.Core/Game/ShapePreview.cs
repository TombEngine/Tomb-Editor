using System;
using System.Collections.Generic;
using TombIDE.Core.Engines;

namespace TombIDE.Core.Game;

/// <summary>
/// What the picture looks like on a screen of a shape, as far as the page tells it in a caption.
/// </summary>
public enum PreviewMode
{
	/// <summary>The picture fills the screen as it is (the shapes are the same).</summary>
	Fills,

	/// <summary>The picture is stretched to the screen, and is a little distorted.</summary>
	Stretched,

	/// <summary>The picture keeps its shape and is centered with bars at its sides.</summary>
	SideBars,

	/// <summary>The picture fills the screen and its sides are cut off.</summary>
	CroppedAtSides,

	/// <summary>The picture fills the screen and its top and bottom are cut off.</summary>
	CroppedAtTopAndBottom
}

/// <summary>
/// A rectangle in fractions of a frame or of a picture: <c>0</c> to <c>1</c> across and down.
/// </summary>
/// <param name="X">The left edge.</param>
/// <param name="Y">The top edge.</param>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
public readonly record struct FractionRect(double X, double Y, double Width, double Height)
{
	/// <summary>The whole frame or picture.</summary>
	public static readonly FractionRect Whole = new(0d, 0d, 1d, 1d);
}

/// <summary>
/// How a game draws a picture on a screen: which part of the picture is shown, and where on the screen it is drawn.
/// </summary>
/// <param name="Mode">What the result is.</param>
/// <param name="Source">The part of the picture that is shown, in fractions of the picture.</param>
/// <param name="Destination">The part of the screen that the picture is drawn on, in fractions of the screen; the rest of the screen is black.</param>
public sealed record ShapeLayout(PreviewMode Mode, FractionRect Source, FractionRect Destination);

/// <summary>
/// A picture that the game can pick among for a screen: the picture itself, or a version that is made for a shape.
/// </summary>
/// <param name="Name">What names the picture to the caller (a file name, the folder of the version); the game's pick is returned by it.</param>
/// <param name="Size">The size of the picture in pixels, which is the shape that it is drawn in.</param>
/// <param name="RankShape">The shape that the game ranks the picture as when it picks: the shape of its folder for a version, and the shape that the engine counts a picture as for the picture itself.</param>
public sealed record ShapePicture(string Name, ImageSize Size, ScreenShape RankShape);

/// <summary>
/// What the game does on a screen of a shape.
/// </summary>
/// <param name="Picture">The picture that the game uses.</param>
/// <param name="Layout">How it draws it.</param>
public sealed record ShapePreviewResult(ShapePicture Picture, ShapeLayout Layout);

/// <summary>
/// The geometry of the screen shape preview (plan step 8.2b, rules U16 to U18 of the Game page design): which picture a game uses on a screen of a shape, and how it draws it. The rules
/// are a few lines of arithmetic, written from what the engines document; no engine code is used.
/// </summary>
public static class ShapePreview
{
	// A picture whose shape differs from the screen's by this much or less is stretched to fill (TRX).
	private const double StretchTolerance = 0.10;

	// Shapes that differ by less than this are the same shape for the caption.
	private const double SameShapeTolerance = 0.005;

	private const double Epsilon = 1e-9;

	/// <summary>
	/// Finds out what the game does with a slot's picture on a screen: it picks the picture whose rank shape is nearest to the shape of the screen, and draws it by the slot's rule.
	/// </summary>
	/// <param name="fit">How the game draws a picture on a screen of another shape.</param>
	/// <param name="screen">The shape of the screen.</param>
	/// <param name="pictures">The picture itself first, then its versions.</param>
	/// <returns>The picture and how it is drawn.</returns>
	/// <exception cref="ArgumentException">There is no picture.</exception>
	public static ShapePreviewResult Preview(ScreenFit fit, ScreenShape screen, IReadOnlyList<ShapePicture> pictures)
	{
		ShapePicture picture = Pick(pictures, screen);
		double pictureRatio = (double)picture.Size.Width / picture.Size.Height;

		return new ShapePreviewResult(picture, Layout(fit, screen.Ratio, pictureRatio));
	}

	/// <summary>
	/// Picks the picture that the game uses on a screen: the one whose rank shape has the smallest relative difference to the shape of the screen. Of pictures that are equally near, the
	/// first one is used.
	/// </summary>
	/// <param name="pictures">The picture itself first, then its versions.</param>
	/// <param name="screen">The shape of the screen.</param>
	/// <returns>The picture.</returns>
	/// <exception cref="ArgumentException">There is no picture.</exception>
	public static ShapePicture Pick(IReadOnlyList<ShapePicture> pictures, ScreenShape screen)
	{
		if (pictures.Count == 0)
			throw new ArgumentException("There is no picture to pick from.", nameof(pictures));

		ShapePicture best = pictures[0];
		double bestError = double.MaxValue;

		foreach (ShapePicture picture in pictures)
		{
			double error = Math.Abs(picture.RankShape.Ratio / screen.Ratio - 1d);

			if (error < bestError - Epsilon)
			{
				best = picture;
				bestError = error;
			}
		}

		return best;
	}

	/// <summary>
	/// Works out how a picture is drawn on a screen.
	/// </summary>
	/// <param name="fit">How the game draws a picture on a screen of another shape.</param>
	/// <param name="screenRatio">The width of the screen divided by its height.</param>
	/// <param name="pictureRatio">The width of the picture divided by its height.</param>
	/// <returns>The layout.</returns>
	public static ShapeLayout Layout(ScreenFit fit, double screenRatio, double pictureRatio)
	{
		double relative = pictureRatio / screenRatio;
		bool sameShape = Math.Abs(relative - 1d) < SameShapeTolerance;

		switch (fit)
		{
			case ScreenFit.None:
				return new ShapeLayout(PreviewMode.Fills, FractionRect.Whole, FractionRect.Whole);

			case ScreenFit.Stretch:
				return new ShapeLayout(sameShape ? PreviewMode.Fills : PreviewMode.Stretched, FractionRect.Whole, FractionRect.Whole);

			case ScreenFit.Smart:
				if (Math.Abs(relative - 1d) <= StretchTolerance + Epsilon)
					return new ShapeLayout(sameShape ? PreviewMode.Fills : PreviewMode.Stretched, FractionRect.Whole, FractionRect.Whole);

				// A picture that is narrower than the screen keeps its height and is centered with bars; a wider one keeps its height and its middle is shown.
				return relative < 1d ? SideBars(relative) : CroppedAtSides(relative);

			default:
				if (sameShape)
					return new ShapeLayout(PreviewMode.Fills, FractionRect.Whole, FractionRect.Whole);

				// The picture covers the screen: a screen that is wider than the picture shows the middle of its height, a narrower one the middle of its width.
				return relative < 1d ? CroppedAtTopAndBottom(relative) : CroppedAtSides(relative);
		}
	}

	private static ShapeLayout SideBars(double relative)
		=> new(PreviewMode.SideBars, FractionRect.Whole, new FractionRect((1d - relative) / 2d, 0d, relative, 1d));

	private static ShapeLayout CroppedAtSides(double relative)
	{
		double shown = 1d / relative;

		return new ShapeLayout(PreviewMode.CroppedAtSides, new FractionRect((1d - shown) / 2d, 0d, shown, 1d), FractionRect.Whole);
	}

	private static ShapeLayout CroppedAtTopAndBottom(double relative)
		=> new(PreviewMode.CroppedAtTopAndBottom, new FractionRect(0d, (1d - relative) / 2d, 1d, relative), FractionRect.Whole);
}
