using Nickelony.Toolkit.Localization;
using System.Collections.Generic;
using System.Linq;
using TombIDE.Core.Engines;
using TombIDE.Core.Game;

namespace TombIDE.Presentation.Game;

/// <summary>
/// The words for what is wrong with a picture and for the fixes that are offered (design U05): the subject of a problem row ("Size"), the sentence, and the label of the button of a fix.
/// One place makes them for the slots of the page, so that the rows read the same wherever a picture is checked.
/// </summary>
/// <param name="text">The texts.</param>
public sealed class ImageProblemText(Localizer text)
{
	/// <summary>
	/// Gets the subject of a problem row.
	/// </summary>
	/// <param name="problem">The problem.</param>
	/// <returns>The subject: <c>Size</c>, <c>Transparency</c>.</returns>
	public string Subject(ImageProblem problem)
		=> text["TombIDE.Shell.Game.Problem." + problem.Kind + ".Subject"];

	/// <summary>
	/// Gets the sentence of a problem row.
	/// </summary>
	/// <param name="problem">The problem.</param>
	/// <param name="pictureFileName">The file name of the main picture of the slot, which a version shares.</param>
	/// <param name="versionCount">How many versions for other shapes the picture has, which the sentence about the file names of the versions counts.</param>
	/// <returns>What is wrong, and what the game accepts.</returns>
	public string Sentence(ImageProblem problem, string pictureFileName = "", int versionCount = 0) => problem.Kind switch
	{
		ImageProblemKind.Size => text.Format("TombIDE.Shell.Game.Problem.Size.Text", problem.Actual?.ToString() ?? string.Empty, JoinSizes(problem.Expected)),
		ImageProblemKind.VersionFileName when problem.Shape is not null => text.Format("TombIDE.Shell.Game.Problem.VersionFileName.Text", pictureFileName, TypeName(problem.FileName)),
		ImageProblemKind.VersionFileName => text.Format(versionCount == 1 ? "TombIDE.Shell.Game.Problem.VersionFileName.PictureTextOne" : "TombIDE.Shell.Game.Problem.VersionFileName.PictureText", TypeName(problem.FileName)),
		ImageProblemKind.VersionShape => text.Format("TombIDE.Shell.Game.Problem.VersionShape.Text", problem.Shape?.Name ?? string.Empty),
		ImageProblemKind.Missing => text.Format("TombIDE.Shell.Game.Problem.Missing.Text", problem.FileName ?? string.Empty),
		_ => text["TombIDE.Shell.Game.Problem." + problem.Kind + ".Text"]
	};

	/// <summary>
	/// Gets the name of a file type as it reads in a sentence.
	/// </summary>
	/// <param name="extension">The extension, with its dot.</param>
	/// <returns>The type: <c>WEBP</c>.</returns>
	private static string TypeName(string? extension)
		=> (extension ?? string.Empty).TrimStart('.').ToUpperInvariant();

	/// <summary>
	/// Gets the label of the button of a fix.
	/// </summary>
	/// <param name="fix">The fix.</param>
	/// <param name="problem">The problem that the fix is offered for.</param>
	/// <returns>The label: <c>Fit</c>, <c>Resize to 512 x 256</c>.</returns>
	public string FixLabel(ImageFixKind fix, ImageProblem problem) => fix switch
	{
		ImageFixKind.Resize => text.Format("TombIDE.Shell.Game.Fix.Resize", problem.Target?.ToString() ?? string.Empty),
		ImageFixKind.CropToShape => text.Format("TombIDE.Shell.Game.Fix.CropToShape", problem.Shape?.Name ?? string.Empty),
		_ => text["TombIDE.Shell.Game.Fix." + fix]
	};

	/// <summary>
	/// Gets the sizes that the game accepts, as a sentence part.
	/// </summary>
	/// <param name="sizes">The sizes.</param>
	/// <returns>The sizes: <c>512 x 256, 768 x 384 or 1024 x 512</c>.</returns>
	public string JoinSizes(IReadOnlyList<ImageSize> sizes)
	{
		string[] names = [.. sizes.Select(static size => size.ToString())];

		return names.Length switch
		{
			0 => string.Empty,
			1 => names[0],
			_ => string.Join(", ", names[..^1]) + " " + text["TombIDE.Shell.Game.Or"] + " " + names[^1]
		};
	}

	/// <summary>
	/// Gets the words for the rules of a slot, for the tooltip of its file line.
	/// </summary>
	/// <param name="slot">The slot.</param>
	/// <returns>The formats, the sizes and the transparency that the game accepts.</returns>
	public string Rules(ImageSlot slot)
	{
		ImageRules rules = slot.Rules;
		string formats = string.Join(", ", rules.AcceptedExtensions.Select(static extension => extension.TrimStart('.').ToUpperInvariant()).Distinct());
		var lines = new List<string> { text.Format("TombIDE.Shell.Game.Rules.Formats", formats) };

		lines.Add(rules.AllowedSizes.Count == 0 ? text["TombIDE.Shell.Game.Rules.AnySize"] : text.Format("TombIDE.Shell.Game.Rules.Sizes", JoinSizes(rules.AllowedSizes)));

		if (rules.Alpha == AlphaRule.Binary)
			lines.Add(text["TombIDE.Shell.Game.Rules.BinaryAlpha"]);

		if (rules.BlackIsTransparent)
			lines.Add(text["TombIDE.Shell.Game.Rules.BlackIsTransparent"]);

		return string.Join(System.Environment.NewLine, lines);
	}
}
