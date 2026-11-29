using System.Collections.Generic;
using TombIDE.Core.Engines;

namespace TombIDE.Core.Game;

/// <summary>
/// What is wrong with a picture, or with the file of a slot (plan step 8.2b, rules U05).
/// </summary>
public enum ImageProblemKind
{
	/// <summary>The file is not a picture that can be read.</summary>
	Unreadable,

	/// <summary>The size is not one that the game accepts.</summary>
	Size,

	/// <summary>The game does not blend, and the picture has pixels that are neither transparent nor opaque.</summary>
	PartialAlpha,

	/// <summary>A version for a screen shape has to have the file name of the picture, so it has to be a file of the same type as the picture.</summary>
	VersionFileName,

	/// <summary>A version is not near the shape of its folder.</summary>
	VersionShape,

	/// <summary>The script names a picture that the project does not have.</summary>
	Missing,

	/// <summary>The script that names the picture was not found, or does not name it in a place that the page can change.</summary>
	ScriptMissing
}

/// <summary>
/// A change that makes a picture fit its slot. A fix never upscales, never crops without being chosen, and is applied to the copy that the IDE writes, never to the file of the user.
/// </summary>
public enum ImageFixKind
{
	/// <summary>Scale down to fit inside the size, and fill the rest with transparency (a logo) or black.</summary>
	Fit,

	/// <summary>Crop the centre to the shape of the size and scale it down to the size.</summary>
	Fill,

	/// <summary>Scale down to the size, which has the shape of the picture.</summary>
	Resize,

	/// <summary>Make every pixel transparent or opaque (alpha 128 and more is opaque).</summary>
	RoundAlpha,

	/// <summary>Crop the centre to the shape of the version's folder.</summary>
	CropToShape,

	/// <summary>Save the picture, its versions and the name in the script as PNG files.</summary>
	SaveBothAsPng,

	/// <summary>Bring back the picture of the package.</summary>
	ResetToDefault
}

/// <summary>
/// A remark about a picture that is not a problem.
/// </summary>
public enum ImageNote
{
	/// <summary>The game takes black as transparent, and the picture has black or near-black colours.</summary>
	BlackIsTransparent
}

/// <summary>
/// One thing that is wrong with a picture, with the fixes that are offered for it.
/// </summary>
/// <param name="Kind">What is wrong.</param>
/// <param name="Fixes">The fixes, the one that "Fix and Use" applies first; empty when the problem has none (the user chooses another picture).</param>
public sealed record ImageProblem(ImageProblemKind Kind, IReadOnlyList<ImageFixKind> Fixes)
{
	/// <summary>The size that the picture has, for <see cref="ImageProblemKind.Size"/>.</summary>
	public ImageSize? Actual { get; init; }

	/// <summary>The sizes that the game accepts, for <see cref="ImageProblemKind.Size"/>.</summary>
	public IReadOnlyList<ImageSize> Expected { get; init; } = [];

	/// <summary>The size that the default fix makes, for <see cref="ImageProblemKind.Size"/>.</summary>
	public ImageSize? Target { get; init; }

	/// <summary>The shape of the version, for <see cref="ImageProblemKind.VersionShape"/> and for <see cref="ImageProblemKind.VersionFileName"/> of a version that is added (not of the picture itself).</summary>
	public ScreenShape? Shape { get; init; }

	/// <summary>A file name that the problem is about (the picture that is missing; the extension that a version has to have, or that the picture would have).</summary>
	public string? FileName { get; init; }

	/// <summary>Whether the problem has a fix.</summary>
	public bool HasFix => Fixes.Count > 0;
}
