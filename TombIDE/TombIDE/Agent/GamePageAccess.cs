using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Engines;
using TombIDE.Core.Game;
using TombIDE.Core.Projects;
using TombIDE.Presentation.Game;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Pages;

namespace TombIDE.Agent;

/// <summary>
/// What the commands of an agent that change what the Game page shows share: finding the project while its Game page is idle, refreshing the page afterwards, and checking a picture
/// for a slot the way the page checks a file that the user chose.
/// </summary>
internal static class GamePageAccess
{
	/// <summary>
	/// Finds the project of a command, and its Game page if the page was made, and checks that neither is busy.
	/// </summary>
	/// <param name="shell">The shell.</param>
	/// <param name="project">The project argument of the command.</param>
	/// <param name="cancellationToken">A token that cancels the wait for the project.</param>
	/// <returns>The project and its Game page, or <see langword="null"/> for a page that was not made.</returns>
	/// <exception cref="CommandUnavailableException">The project is busy, or its Game page is changing a file.</exception>
	public static async Task<(ProjectSessionViewModel Session, GamePageViewModel? Page)> FindIdleAsync(ShellViewModel shell, string? project, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, project, cancellationToken).ConfigureAwait(true);

		AgentProjects.RequireIdle(session);

		var page = session.GetPage(ShellPageIds.Game) as GamePageViewModel;

		// The page writes the same files while it is busy, whether it is in front or not.
		if (page is { Busy.IsIdle: false })
			throw new CommandUnavailableException($"The Game page of '{session.Name}' is changing a file. Wait for it to end, then try again.");

		return (session, page);
	}

	/// <summary>
	/// Reads the files of the Game page again, so it shows what a command changed.
	/// </summary>
	/// <param name="page">The page, or <see langword="null"/> when it was not made.</param>
	/// <returns>A task that is complete when the page shows the files.</returns>
	public static async Task RefreshAsync(GamePageViewModel? page)
	{
		if (page is null)
			return;

		await page.Loaded.ConfigureAwait(true);
		await page.RefreshAsync().ConfigureAwait(true);
	}

	/// <summary>
	/// Checks that a file that an agent gave exists.
	/// </summary>
	/// <param name="file">The full path.</param>
	/// <returns>The full path.</returns>
	/// <exception cref="CommandInvalidArgumentsException">The path is not a full path, or no file has it.</exception>
	public static string RequireExistingFile(string? file)
	{
		string path = AgentProjects.RequireFullPath(file, "file");

		return File.Exists(path) ? path : throw new CommandInvalidArgumentsException($"The file {path} does not exist.");
	}

	/// <summary>The refusal of a command for a project of the legacy structure, which has no launcher.</summary>
	/// <param name="session">The project.</param>
	/// <returns>The exception.</returns>
	public static CommandUnavailableException NoLauncher(ProjectSessionViewModel session)
		=> new($"The project '{session.Name}' has no launcher: it has the legacy project structure, whose game is started by the program of the engine.");

	/// <summary>
	/// Checks a picture for a slot, or for the version of its picture for a shape of screen, as the page checks a file that the user chose, and applies the fixes that the agent named,
	/// as the user picks them on the page.
	/// </summary>
	/// <param name="images">The store of the pictures.</param>
	/// <param name="current">Gives the project as it is now.</param>
	/// <param name="slot">The slot.</param>
	/// <param name="shape">The shape of screen of the version, or <see langword="null"/> for the picture itself.</param>
	/// <param name="file">The full path of the picture.</param>
	/// <param name="fixes">The fixes to apply; each must be offered for a problem of the picture.</param>
	/// <param name="cancellationToken">A token that cancels the check.</param>
	/// <returns>The picture, ready to be written.</returns>
	/// <exception cref="CommandInvalidArgumentsException">The file is no picture, a fix is not offered, or the picture has a problem that the fixes leave.</exception>
	public static async Task<ImageCandidate> CheckPictureAsync(
		IImageSlotStore images,
		Func<Project> current,
		ImageSlot slot,
		ScreenShape? shape,
		string? file,
		IReadOnlyCollection<PictureFix> fixes,
		CancellationToken cancellationToken)
	{
		string path = RequireExistingFile(file);

		ImageCandidate candidate = shape is { } versionShape
			? await images.CheckVersionAsync(current, slot, versionShape, path, cancellationToken).ConfigureAwait(true)
			: await images.CheckAsync(current, slot, path, cancellationToken).ConfigureAwait(true);

		if (candidate.IsUnreadable)
			throw new CommandInvalidArgumentsException($"The file {path} is not a picture that can be read.");

		foreach (PictureFix fix in fixes.Distinct())
		{
			ImageFixKind kind = ToKind(fix);

			if (!candidate.Problems.Any(problem => problem.Fixes.Contains(kind)))
				throw new CommandInvalidArgumentsException($"The picture {path} is not offered the fix {FixName(kind)}. {DescribeProblems(candidate.Problems)}");

			candidate = candidate.ApplyFix(kind);
		}

		return candidate.IsReady
			? candidate
			: throw new CommandInvalidArgumentsException($"The picture {path} cannot be used as it is. {DescribeProblems(candidate.Problems)}");
	}

	/// <summary>
	/// Describes a problem of a picture with the fixes that an agent can name for it.
	/// </summary>
	/// <param name="problem">The problem.</param>
	/// <returns>The text.</returns>
	public static string DescribeProblem(ImageProblem problem)
	{
		string text = problem.Kind == ImageProblemKind.Size && problem.Actual is { } actual
			? $"Size: the picture is {actual.Width} x {actual.Height} pixels; the slot takes {string.Join(", ", problem.Expected.Select(static size => size.Width + " x " + size.Height))}."
			: problem.Kind + (problem.FileName is { } name ? " (" + name + ")" : string.Empty) + ".";

		string[] fixes = [.. problem.Fixes.Select(FixName).OfType<string>()];

		return fixes.Length > 0 ? text + " Fixes: " + string.Join(", ", fixes) + "." : text + " It has no fix that a command names: use another picture.";
	}

	/// <summary>
	/// Tells the problems of a picture, each with its fixes.
	/// </summary>
	/// <param name="problems">The problems.</param>
	/// <returns>The text.</returns>
	public static string DescribeProblems(IEnumerable<ImageProblem> problems)
		=> string.Join(" ", problems.Select(DescribeProblem));

	/// <summary>
	/// Tells why a change of a slot was not made.
	/// </summary>
	/// <param name="what">What was to change, such as "the splash screen of 'My Game'".</param>
	/// <param name="exception">The refusal of the store.</param>
	/// <returns>The exception for the agent.</returns>
	public static CommandUnavailableException NotChanged(string what, ImageSlotException exception)
		=> new($"{what} was not changed ({exception.Problem}{(exception.Detail is { } detail ? ": " + detail : string.Empty)}): {exception.Message}", exception);

	// The fix of the page as an agent names it, as the arguments spell it: the reset of a slot is its own argument.
	private static string? FixName(ImageFixKind kind)
		=> kind switch
		{
			ImageFixKind.Fit => "fit",
			ImageFixKind.Fill => "fill",
			ImageFixKind.Resize => "resize",
			ImageFixKind.RoundAlpha => "roundAlpha",
			ImageFixKind.CropToShape => "cropToShape",
			ImageFixKind.SaveBothAsPng => "saveBothAsPng",
			ImageFixKind.ResetToDefault => "reset to the picture of the engine (reset true)",
			_ => null
		};

	private static ImageFixKind ToKind(PictureFix fix)
		=> fix switch
		{
			PictureFix.Fit => ImageFixKind.Fit,
			PictureFix.Fill => ImageFixKind.Fill,
			PictureFix.Resize => ImageFixKind.Resize,
			PictureFix.RoundAlpha => ImageFixKind.RoundAlpha,
			PictureFix.CropToShape => ImageFixKind.CropToShape,
			PictureFix.SaveBothAsPng => ImageFixKind.SaveBothAsPng,
			_ => throw new CommandInvalidArgumentsException($"{fix} is not a fix of a picture.")
		};
}
