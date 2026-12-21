using Nickelony.Toolkit.Commands;
using NLog;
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
using TombIDE.ScriptingStudio.Agent;
using TombLib.Workbench.Commands;

namespace TombIDE.Agent;

/// <summary>
/// The commands of an agent for what the player sees of a project before the game: the name of the launcher, its icon, and the picture of its splash screen.
/// </summary>
/// <remarks>
/// They do what the Game page does, through the same services, and check a name, an icon or a picture the way the page does before anything is written; where the page asks the user to choose
/// a fix, the agent names it or is refused. They refuse while the Game page is busy. The files are written at once; the Undo that the page offers in the status bar is not offered for a change of
/// an agent. The Game page and the lists of projects show the change before the command answers.
/// </remarks>
internal sealed class BrandingCommands(ShellViewModel shell, ILauncherRenamer launcherNames, ILauncherIconService icons, IImageSlotStore images) : ICommandContributor
{
	private const string Category = "Game";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <inheritdoc/>
	public string Contributor => "agent.branding";

	/// <inheritdoc/>
	public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
	{
		yield return CommandDescriptor
			.Create<RenameLauncherArguments, LauncherRenameAnswer>(AgentCommandIds.RenameLauncher, CommandKind.Action, RenameLauncherAsync)
			.WithTitle("Rename Launcher")
			.WithCategory(Category)
			.WithDescription("Renames the launcher of a project (PLAY.exe of a new project), the program that the player starts, as Rename Launcher of the Game page does. A name that the dialog refuses is refused with the reason, and a launcher that is running cannot be renamed. A project of the legacy structure has no launcher.");

		yield return CommandDescriptor
			.Create<ChangeIconArguments, LauncherIconAnswer>(AgentCommandIds.ChangeGameIcon, CommandKind.Action, ChangeIconAsync)
			.WithTitle("Change Game Icon")
			.WithCategory(Category)
			.WithDescription("Writes an icon into the launcher of a project, from an .ico file or the default icon of the engine, as the Launcher icon section of the Game page does. The icon needs images of 256, 48, 32 and 16 pixels. A signed launcher cannot take another icon, and a running one cannot be written. Answers the icon as it is after the command.");

		yield return CommandDescriptor
			.Create<ChangeSplashArguments, SplashAnswer>(AgentCommandIds.ChangeSplash, CommandKind.Action, ChangeSplashAsync)
			.WithTitle("Change Splash Picture")
			.WithCategory(Category)
			.WithDescription("Sets or removes the picture that the launcher shows on its splash screen (splash.bmp in the engine folder), as the Splash screen section of the Game page does. The launcher takes a 2 to 1 picture of 512 x 256, 768 x 384 or 1024 x 512 pixels; another size needs a fix. The bars and colors of the splash screen are not changed. Answers the picture as it is after the command.");
	}

	private async Task<LauncherRenameAnswer> RenameLauncherAsync(RenameLauncherArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		(ProjectSessionViewModel session, GamePageViewModel? page) = await FindIdleAsync(arguments.Project, cancellationToken).ConfigureAwait(true);
		LauncherNameCheck check = launcherNames.Check(session.Session.Project, arguments.Name ?? string.Empty);

		switch (check.Status)
		{
			case LauncherNameStatus.NoLauncher:
				throw NoLauncher(session);

			case LauncherNameStatus.Unchanged:
				string current = session.Session.Project.FindProjectLauncher() ?? string.Empty;

				return new LauncherRenameAnswer(Renamed: false, current, current);

			case not LauncherNameStatus.Ok:
				throw new CommandInvalidArgumentsException($"The launcher cannot be named '{check.FileName}': {Reason(check.Status)}");
		}

		LauncherRenameResult result;

		try
		{
			result = await launcherNames.RenameAsync(() => session.Session.Project, arguments.Name ?? string.Empty, cancellationToken).ConfigureAwait(true);
		}
		catch (LauncherRenameException exception) when (exception.Status == LauncherNameStatus.Failed)
		{
			throw new CommandUnavailableException($"The launcher of '{session.Name}' could not be renamed: it may be running. Stop the game (game.stop) and try again.", exception);
		}
		catch (LauncherRenameException exception)
		{
			throw new CommandInvalidArgumentsException($"The launcher cannot be named '{check.FileName}': {Reason(exception.Status)}", exception);
		}

		s_logger.Info("An agent renamed the launcher of {0} from {1} to {2}.", session.Name, result.OldPath, result.NewPath);

		// The lists of projects show the icon of the launcher: they follow it to its new name, as after the dialog.
		await session.RefreshLauncherAsync().ConfigureAwait(true);
		await RefreshAsync(page).ConfigureAwait(true);

		return new LauncherRenameAnswer(Renamed: true, result.OldPath, result.NewPath);
	}

	private async Task<LauncherIconAnswer> ChangeIconAsync(ChangeIconArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		if (arguments.Reset == !string.IsNullOrWhiteSpace(arguments.File))
			throw new CommandInvalidArgumentsException("Give either file, the full path of an .ico file, or reset true for the default icon of the engine.");

		(ProjectSessionViewModel session, GamePageViewModel? page) = await FindIdleAsync(arguments.Project, cancellationToken).ConfigureAwait(true);
		Func<Project> current = () => session.Session.Project;
		LauncherIconState before = await icons.ReadAsync(current, cancellationToken).ConfigureAwait(true);

		RequireChangeable(session, before);

		// Reset to Default has nothing to do while the icon is the default; the page offers no Reset then.
		if (arguments.Reset && before.IsDefault)
			return DescribeIcon(before, changed: false);

		LauncherIconCandidate? candidate = arguments.Reset ? null : await CheckIconAsync(arguments.File, arguments.AddMissingSizes, cancellationToken).ConfigureAwait(true);

		try
		{
			_ = candidate is null
				? await icons.ResetAsync(current, cancellationToken).ConfigureAwait(true)
				: await icons.UseAsync(current, candidate, cancellationToken).ConfigureAwait(true);
		}
		catch (LauncherIconException exception)
		{
			throw new CommandUnavailableException($"The icon of the launcher of '{session.Name}' was not changed ({exception.Failure}): {IconFailureReason(exception.Failure)}", exception);
		}

		s_logger.Info("An agent changed the icon of the launcher of {0} ({1}).", session.Name, candidate?.SourceName ?? "the default icon");

		// The launcher keeps its path, so the lists that show its icon are told to read it again.
		session.NotifyLauncherIconChanged();
		await RefreshAsync(page).ConfigureAwait(true);

		return DescribeIcon(await icons.ReadAsync(current, cancellationToken).ConfigureAwait(true), changed: true);
	}

	private async Task<LauncherIconCandidate> CheckIconAsync(string? file, bool addMissingSizes, CancellationToken cancellationToken)
	{
		string path = RequireExistingFile(file);
		LauncherIconCandidate candidate;

		try
		{
			candidate = await icons.CheckAsync(path, cancellationToken).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new CommandUnavailableException($"The icon file {path} could not be read: {exception.Message}", exception);
		}

		if (candidate.IsUnreadable)
			throw new CommandInvalidArgumentsException($"The file {path} is not an icon (.ico) that can be read.");

		if (!candidate.IsReady && addMissingSizes && candidate.CanAddMissingSizes)
			candidate = candidate.AddMissingSizes();

		if (candidate.IsReady)
			return candidate;

		string missing = string.Join(", ", candidate.Problems.Select(static problem => problem.Size + (problem.CanFix ? " (can be made)" : " (cannot be made)")));

		throw new CommandInvalidArgumentsException($"The icon {path} lacks images that the launcher needs, in pixels: {missing}. Give addMissingSizes true to make the ones that can be made from a larger image, or an icon that has them all.");
	}

	private async Task<SplashAnswer> ChangeSplashAsync(ChangeSplashArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		if (arguments.Remove == !string.IsNullOrWhiteSpace(arguments.File))
			throw new CommandInvalidArgumentsException("Give either file, the full path of a picture, or remove true to remove the picture of the splash screen.");

		if (arguments.Remove && arguments.Fix is not null)
			throw new CommandInvalidArgumentsException("A fix is for a picture that is set; leave it out with remove.");

		(ProjectSessionViewModel session, GamePageViewModel? page) = await FindIdleAsync(arguments.Project, cancellationToken).ConfigureAwait(true);
		Func<Project> current = () => session.Session.Project;
		ImageSlot slot = SplashPicture.Slot;

		if (!SplashPicture.IsSupported(session.Session.Project))
			throw NoLauncher(session);

		ImageChange? change;

		try
		{
			if (arguments.Remove)
			{
				change = await images.RemoveAsync(current, slot, cancellationToken).ConfigureAwait(true);
			}
			else
			{
				ImageCandidate candidate = await CheckSplashAsync(current, arguments.File, arguments.Fix, cancellationToken).ConfigureAwait(true);

				change = await images.UseAsync(current, slot, candidate, session.ScriptRequests, cancellationToken).ConfigureAwait(true);
			}
		}
		catch (ImageSlotException exception)
		{
			throw new CommandUnavailableException($"The splash screen of '{session.Name}' was not changed ({exception.Problem}{(exception.Detail is { } detail ? ": " + detail : string.Empty)}): {exception.Message}", exception);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new CommandUnavailableException($"The splash screen of '{session.Name}' was not changed: {exception.Message}", exception);
		}

		if (change is not null)
		{
			s_logger.Info("An agent changed the splash picture of {0} ({1}).", session.Name, change.Kind);

			await RefreshAsync(page).ConfigureAwait(true);
		}

		ImageSlotState state = await images.ReadAsync(current, slot, cancellationToken).ConfigureAwait(true);

		return new SplashAnswer(change is not null, state.Status.ToString(), state.PicturePath, state.Info?.Size.Width, state.Info?.Size.Height, [.. state.CountedProblems.Select(DescribeProblem)]);
	}

	// The picture is checked as the page checks a file that the user chose; a fix is applied only when the agent named one that the picture is offered, as the user chooses one on the page.
	private async Task<ImageCandidate> CheckSplashAsync(Func<Project> current, string? file, SplashPictureFix? fix, CancellationToken cancellationToken)
	{
		string path = RequireExistingFile(file);
		ImageCandidate candidate = await images.CheckAsync(current, SplashPicture.Slot, path, cancellationToken).ConfigureAwait(true);

		if (candidate.IsUnreadable)
			throw new CommandInvalidArgumentsException($"The file {path} is not a picture that can be read.");

		if (fix is { } named)
		{
			ImageFixKind kind = named switch
			{
				SplashPictureFix.Resize => ImageFixKind.Resize,
				SplashPictureFix.Fit => ImageFixKind.Fit,
				_ => ImageFixKind.Fill
			};

			if (!candidate.Problems.Any(problem => problem.Fixes.Contains(kind)))
				throw new CommandInvalidArgumentsException($"The picture {path} is not offered the fix {named}. {DescribeProblems(candidate)}");

			candidate = candidate.ApplyFix(kind);
		}

		return candidate.IsReady
			? candidate
			: throw new CommandInvalidArgumentsException($"The picture {path} cannot be used as it is. {DescribeProblems(candidate)}");
	}

	private async Task<(ProjectSessionViewModel Session, GamePageViewModel? Page)> FindIdleAsync(string? project, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, project, cancellationToken).ConfigureAwait(true);

		AgentProjects.RequireIdle(session);

		var page = session.GetPage(ShellPageIds.Game) as GamePageViewModel;

		// The page writes the same files while it is busy, whether it is in front or not.
		if (page is { Busy.IsIdle: false })
			throw new CommandUnavailableException($"The Game page of '{session.Name}' is changing a file. Wait for it to end, then try again.");

		return (session, page);
	}

	private static async Task RefreshAsync(GamePageViewModel? page)
	{
		if (page is null)
			return;

		await page.Loaded.ConfigureAwait(true);
		await page.RefreshAsync().ConfigureAwait(true);
	}

	private static string RequireExistingFile(string? file)
	{
		string path = AgentProjects.RequireFullPath(file, "file");

		return File.Exists(path) ? path : throw new CommandInvalidArgumentsException($"The file {path} does not exist.");
	}

	private static void RequireChangeable(ProjectSessionViewModel session, LauncherIconState state)
	{
		if (state.CanChange)
			return;

		throw state.Status switch
		{
			LauncherIconStatus.NoLauncher => NoLauncher(session),
			LauncherIconStatus.Unreadable => new CommandUnavailableException($"The launcher of '{session.Name}' is not a program that can be read: it is damaged, or in use."),
			_ => new CommandUnavailableException($"The launcher of '{session.Name}' is signed: another icon would break its signature.")
		};
	}

	private static CommandUnavailableException NoLauncher(ProjectSessionViewModel session)
		=> new($"The project '{session.Name}' has no launcher: it has the legacy project structure, whose game is started by the program of the engine.");

	private static LauncherIconAnswer DescribeIcon(LauncherIconState state, bool changed)
		=> new(
			changed,
			state.LauncherFile ?? string.Empty,
			state.Status.ToString(),
			[.. state.Images.Where(static image => image.IsSquare).Select(static image => image.Width).Distinct()],
			[.. state.Problems.Select(static problem => problem.Size)],
			state.IsDefault);

	private static string DescribeProblems(ImageCandidate candidate)
		=> string.Join(" ", candidate.Problems.Select(problem => DescribeProblem(problem) + (problem.HasFix ? " Fixes: " + string.Join(", ", problem.Fixes) + "." : " It has no fix.")));

	private static string DescribeProblem(ImageProblem problem)
	{
		if (problem.Kind == ImageProblemKind.Size && problem.Actual is { } actual)
			return $"Size: the picture is {actual.Width} x {actual.Height} pixels; the launcher takes {string.Join(", ", problem.Expected.Select(static size => size.Width + " x " + size.Height))}.";

		return problem.Kind + (problem.FileName is { } name ? " (" + name + ")" : string.Empty) + ".";
	}

	private static string Reason(LauncherNameStatus status)
		=> status switch
		{
			LauncherNameStatus.Empty => "nothing is left of the name once the characters that a file name cannot have are left out.",
			LauncherNameStatus.Taken => "another file or folder of the project folder has that name.",
			LauncherNameStatus.EngineExecutable => "it is the name of the program of the engine, which the launcher starts.",
			_ => "Windows does not let a file have that name."
		};

	private static string IconFailureReason(LauncherIconFailure failure)
		=> failure switch
		{
			LauncherIconFailure.Signed => "the launcher is signed, and another icon would break its signature.",
			LauncherIconFailure.DefaultMissing => "the default icon of the engine is not in the templates of TombIDE.",
			LauncherIconFailure.CannotTakeIcon => "the launcher has no place for another icon.",
			LauncherIconFailure.WriteFailed => "the launcher cannot be written: it may be running (game.stop stops it), or be read-only.",
			_ => "the launcher cannot be read."
		};
}
