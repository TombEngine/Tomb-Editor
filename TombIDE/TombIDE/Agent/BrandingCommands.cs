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
/// The commands of an agent for what the player sees of a project before the game: the name of the launcher, its icon, and the picture and settings of its splash screen.
/// </summary>
/// <remarks>
/// They do what the Game page does, through the same services, and check a name, an icon or a picture the way the page does before anything is written; where the page asks the user to choose
/// a fix, the agent names it or is refused. They refuse while the Game page is busy. The files are written at once; the Undo that the page offers in the status bar is not offered for a change of
/// an agent. The Game page and the lists of projects show the change before the command answers.
/// </remarks>
internal sealed class BrandingCommands(ShellViewModel shell, ILauncherRenamer launcherNames, ILauncherIconService icons, IImageSlotStore images, ISplashSettingsStore splash) : ICommandContributor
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
			.WithDescription("Writes an icon into the launcher of a project, from an .ico file or the default icon of the engine, or makes the sizes that the icon of the launcher lacks, as the Launcher icon section of the Game page does. The icon needs images of 256, 48, 32 and 16 pixels. A signed launcher cannot take another icon, and a running one cannot be written. Answers the icon as it is after the command.");

		yield return CommandDescriptor
			.Create<ChangeSplashArguments, SplashAnswer>(AgentCommandIds.ChangeSplash, CommandKind.Action, ChangeSplashAsync)
			.WithTitle("Change Splash Picture")
			.WithCategory(Category)
			.WithDescription("Sets or removes the picture that the launcher shows on its splash screen (splash.bmp in the engine folder), as the Splash screen section of the Game page does. The launcher takes a 2 to 1 picture of 512 x 256, 768 x 384 or 1024 x 512 pixels; another size needs a fix. The bars and colors of the splash screen are not changed (game.setSplashSettings changes them). Answers the picture as it is after the command.");

		yield return CommandDescriptor
			.Create<GetSplashArguments, SplashSettingsAnswer>(AgentCommandIds.GetSplash, CommandKind.Query, GetSplashAsync)
			.WithTitle("Get Splash Screen")
			.WithCategory(Category)
			.WithDescription("Reads the splash screen of the launcher of a project, as the Splash screen section of the Game page shows it: the picture, and the settings of splash.xml (the two bars, the color of the text, the accent of the window and how long it is shown). Settings that the user changed a moment ago and that the page has not written yet are answered as the page has them.");

		yield return CommandDescriptor
			.Create<SetSplashSettingsArguments, SplashSettingsAnswer>(AgentCommandIds.SetSplashSettings, CommandKind.Action, SetSplashSettingsAsync)
			.WithTitle("Change Splash Settings")
			.WithCategory(Category)
			.WithDescription("Changes the settings of the splash screen of the launcher (splash.xml in the engine folder), as the controls and Restore Defaults of the Splash screen section of the Game page do: the values that are given change, the others are kept. A value outside the range of its control is refused, not brought into it. The bars need a picture, and a splash.xml that cannot be read or is not a settings file is never written over. The picture is changed by game.changeSplash. Answers the splash screen as it is after the command.");
	}

	private async Task<LauncherRenameAnswer> RenameLauncherAsync(RenameLauncherArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		(ProjectSessionViewModel session, GamePageViewModel? page) = await GamePageAccess.FindIdleAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);
		LauncherNameCheck check = launcherNames.Check(session.Session.Project, arguments.Name ?? string.Empty);

		switch (check.Status)
		{
			case LauncherNameStatus.NoLauncher:
				throw GamePageAccess.NoLauncher(session);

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
		await GamePageAccess.RefreshAsync(page).ConfigureAwait(true);

		return new LauncherRenameAnswer(Renamed: true, result.OldPath, result.NewPath);
	}

	private async Task<LauncherIconAnswer> ChangeIconAsync(ChangeIconArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		bool hasFile = !string.IsNullOrWhiteSpace(arguments.File);

		if (hasFile && arguments.Reset)
			throw new CommandInvalidArgumentsException("Give either file, the full path of an .ico file, or reset true for the default icon of the engine, not both.");

		if (!hasFile && !arguments.Reset && !arguments.AddMissingSizes)
			throw new CommandInvalidArgumentsException("Give file, the full path of an .ico file; reset true for the default icon of the engine; or addMissingSizes true to make the sizes that the icon of the launcher lacks.");

		if (arguments.Reset && arguments.AddMissingSizes)
			throw new CommandInvalidArgumentsException("The default icon of the engine has every size; leave addMissingSizes out with reset.");

		(ProjectSessionViewModel session, GamePageViewModel? page) = await GamePageAccess.FindIdleAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);
		Func<Project> current = () => session.Session.Project;
		LauncherIconState before = await icons.ReadAsync(current, cancellationToken).ConfigureAwait(true);

		RequireChangeable(session, before);

		if (!hasFile && !arguments.Reset)
			return await AddMissingSizesAsync(session, page, before, cancellationToken).ConfigureAwait(true);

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
		await GamePageAccess.RefreshAsync(page).ConfigureAwait(true);

		return DescribeIcon(await icons.ReadAsync(current, cancellationToken).ConfigureAwait(true), changed: true);
	}

	// Add missing sizes of the page, for the icon that the launcher has: it is offered only while a size is missing that a larger image can give.
	private async Task<LauncherIconAnswer> AddMissingSizesAsync(ProjectSessionViewModel session, GamePageViewModel? page, LauncherIconState before, CancellationToken cancellationToken)
	{
		Func<Project> current = () => session.Session.Project;

		if (before.Status == LauncherIconStatus.NoIcon)
			throw new CommandInvalidArgumentsException($"The launcher of '{session.Name}' has no icon to add sizes to. Give an icon file (file) or the default icon of the engine (reset).");

		if (before.Problems.Count == 0)
			throw new CommandInvalidArgumentsException($"The icon of the launcher of '{session.Name}' has every size that it needs; there is nothing to add.");

		// The sizes are made from the largest image, so the icon is completed only when every size that it lacks is smaller than that image.
		if (before.Problems.Any(static problem => !problem.CanFix))
			throw new CommandInvalidArgumentsException($"The icon of the launcher of '{session.Name}' lacks images that cannot be made from a larger one, in pixels: {string.Join(", ", before.Problems.Where(static problem => !problem.CanFix).Select(static problem => problem.Size))}. Give an icon file that has them (file).");

		try
		{
			_ = await icons.AddMissingSizesAsync(current, cancellationToken).ConfigureAwait(true);
		}
		catch (LauncherIconException exception)
		{
			throw new CommandUnavailableException($"The icon of the launcher of '{session.Name}' was not changed ({exception.Failure}): {IconFailureReason(exception.Failure)}", exception);
		}

		s_logger.Info("An agent added the missing sizes to the icon of the launcher of {0}.", session.Name);

		session.NotifyLauncherIconChanged();
		await GamePageAccess.RefreshAsync(page).ConfigureAwait(true);

		return DescribeIcon(await icons.ReadAsync(current, cancellationToken).ConfigureAwait(true), changed: true);
	}

	private async Task<LauncherIconCandidate> CheckIconAsync(string? file, bool addMissingSizes, CancellationToken cancellationToken)
	{
		string path = GamePageAccess.RequireExistingFile(file);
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

		(ProjectSessionViewModel session, GamePageViewModel? page) = await GamePageAccess.FindIdleAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);
		Func<Project> current = () => session.Session.Project;
		ImageSlot slot = SplashPicture.Slot;

		if (!SplashPicture.IsSupported(session.Session.Project))
			throw GamePageAccess.NoLauncher(session);

		ImageChange? change;

		try
		{
			if (arguments.Remove)
			{
				change = await images.RemoveAsync(current, slot, cancellationToken).ConfigureAwait(true);
			}
			else
			{
				PictureFix[] fixes = arguments.Fix is { } fix ? [fix] : [];
				ImageCandidate candidate = await GamePageAccess.CheckPictureAsync(images, current, slot, arguments.File, fixes, cancellationToken).ConfigureAwait(true);

				change = await images.UseAsync(current, slot, candidate, session.ScriptRequests, cancellationToken).ConfigureAwait(true);
			}
		}
		catch (ImageSlotException exception)
		{
			throw GamePageAccess.NotChanged($"The splash screen of '{session.Name}'", exception);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new CommandUnavailableException($"The splash screen of '{session.Name}' was not changed: {exception.Message}", exception);
		}

		if (change is not null)
		{
			s_logger.Info("An agent changed the splash picture of {0} ({1}).", session.Name, change.Kind);

			await GamePageAccess.RefreshAsync(page).ConfigureAwait(true);
		}

		return await DescribeSplashPictureAsync(current, change is not null, cancellationToken).ConfigureAwait(true);
	}

	private async Task<SplashSettingsAnswer> GetSplashAsync(GetSplashArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = await AgentProjects.FindStartedAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);
		Func<Project> current = () => session.Session.Project;

		if (!SplashPicture.IsSupported(session.Session.Project))
			throw GamePageAccess.NoLauncher(session);

		SplashSettingsRead read = await ReadSettingsAsync(session, cancellationToken).ConfigureAwait(true);

		// A change of the user that waits to be written is newer than the file: the answer is what the page shows, as the file will have it.
		SplashSettings settings = session.GetPage(ShellPageIds.Game) is GamePageViewModel { Splash: { HasPendingSave: true } section } ? section.Settings : read.Settings;

		return await DescribeSplashAsync(session, settings, read.Status, changed: false, cancellationToken).ConfigureAwait(true);
	}

	private async Task<SplashSettingsAnswer> SetSplashSettingsAsync(SetSplashSettingsArguments arguments, CommandContext context, CancellationToken cancellationToken)
	{
		SplashSettingsChange change = ToChange(arguments);

		(ProjectSessionViewModel session, GamePageViewModel? page) = await GamePageAccess.FindIdleAsync(shell, arguments.Project, cancellationToken).ConfigureAwait(true);
		Func<Project> current = () => session.Session.Project;

		if (!SplashPicture.IsSupported(session.Session.Project))
			throw GamePageAccess.NoLauncher(session);

		// What the user changed a moment ago is written first, so the change of the agent starts from it and is not written over by the save that waits.
		if (page is not null)
		{
			await page.Loaded.ConfigureAwait(true);
			await page.Splash.FlushAsync().ConfigureAwait(true);
		}

		SplashSettingsRead read = await ReadSettingsAsync(session, cancellationToken).ConfigureAwait(true);

		if (!read.CanWrite)
			throw new CommandUnavailableException($"The splash.xml of '{session.Name}' {(read.Status == SplashFileStatus.Unreadable ? "cannot be read: another program may hold it" : "is not a settings file")}, so it is not written over. Mend or remove the file, then try again.");

		if (change.ChangesBars)
		{
			ImageSlotState picture = await images.ReadAsync(current, SplashPicture.Slot, cancellationToken).ConfigureAwait(true);

			if (picture.Status is not (ImageSlotStatus.Default or ImageSlotStatus.Custom))
				throw new CommandInvalidArgumentsException($"The splash screen of '{session.Name}' has no picture, and the bars are drawn only around one, so the Game page does not let them be changed. Set a picture first (game.changeSplash).");
		}

		SplashSettings start = arguments.RestoreDefaults ? SplashSettings.Default : read.Settings;
		SplashSettings next;

		try
		{
			next = change.ApplyTo(start);
		}
		catch (ArgumentException exception)
		{
			throw new CommandInvalidArgumentsException(exception.Message, exception);
		}

		SplashWriteResult result;

		try
		{
			result = await splash.WriteAsync(current, next, cancellationToken).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new CommandUnavailableException($"The splash.xml of '{session.Name}' could not be written: {exception.Message}", exception);
		}

		if (result == SplashWriteResult.Refused)
			throw new CommandUnavailableException($"The splash.xml of '{session.Name}' cannot be read or is not a settings file, so it is not written over.");

		if (result == SplashWriteResult.Written)
		{
			s_logger.Info("An agent changed the splash settings of {0}.", session.Name);

			await GamePageAccess.RefreshAsync(page).ConfigureAwait(true);
		}

		SplashSettingsRead after = await ReadSettingsAsync(session, cancellationToken).ConfigureAwait(true);

		return await DescribeSplashAsync(session, after.Settings, after.Status, result == SplashWriteResult.Written, cancellationToken).ConfigureAwait(true);
	}

	private async Task<SplashSettingsRead> ReadSettingsAsync(ProjectSessionViewModel session, CancellationToken cancellationToken)
	{
		try
		{
			return await splash.ReadAsync(() => session.Session.Project, cancellationToken).ConfigureAwait(true);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			throw new CommandUnavailableException($"The splash.xml of '{session.Name}' could not be read: {exception.Message}", exception);
		}
	}

	private async Task<SplashAnswer> DescribeSplashPictureAsync(Func<Project> current, bool changed, CancellationToken cancellationToken)
	{
		ImageSlotState state = await images.ReadAsync(current, SplashPicture.Slot, cancellationToken).ConfigureAwait(true);

		return new SplashAnswer(changed, state.Status.ToString(), state.PicturePath, state.Info?.Size.Width, state.Info?.Size.Height, [.. state.CountedProblems.Select(GamePageAccess.DescribeProblem)]);
	}

	private async Task<SplashSettingsAnswer> DescribeSplashAsync(ProjectSessionViewModel session, SplashSettings settings, SplashFileStatus status, bool changed, CancellationToken cancellationToken)
	{
		SplashAnswer picture = await DescribeSplashPictureAsync(() => session.Session.Project, changed: false, cancellationToken).ConfigureAwait(true);

		return new SplashSettingsAnswer(
			changed,
			picture,
			splash.FindFile(session.Session.Project) ?? string.Empty,
			status.ToString(),
			status is SplashFileStatus.Read or SplashFileStatus.Missing,
			DescribeBar(settings.TopBar),
			DescribeBar(settings.BottomBar),
			settings.FontColor.ToHtml(),
			settings.WindowAccent.ToString(),
			[.. SplashSettingsChange.AllowedAccents(settings.WindowAccent).Select(static accent => accent.ToString())],
			settings.DisplayTimeMilliseconds / 1000.0);
	}

	private static SplashBarSettings DescribeBar(SplashBar bar)
		=> new(bar.Flow.ToString(), bar.StartColor.ToHtml(), bar.StartAlpha, bar.EndColor.ToHtml(), bar.EndAlpha);

	// The values of the agent in the types of the settings; a value that is not one of its kind is refused here, a value out of its range by the change.
	private static SplashSettingsChange ToChange(SetSplashSettingsArguments arguments)
	{
		int? time = null;

		if (arguments.DisplaySeconds is { } seconds)
		{
			if (!double.IsFinite(seconds))
				throw new CommandInvalidArgumentsException("displaySeconds is a number of seconds from 1.0 to 5.0.");

			// The page keeps one decimal of a second.
			time = (int)Math.Round(Math.Round(seconds, 1, MidpointRounding.AwayFromZero) * 1000.0);
		}

		return new SplashSettingsChange(
			ParseName<SplashAccent>(arguments.Accent, "accent"),
			ToBarChange(arguments.TopBar, "topBar"),
			ToBarChange(arguments.BottomBar, "bottomBar"),
			ParseColor(arguments.TextColor, "textColor"),
			time);
	}

	private static SplashBarChange? ToBarChange(SplashBarSettings? bar, string name)
		=> bar is null
			? null
			: new SplashBarChange(
				ParseName<SplashGradientFlow>(bar.Flow, name + ".flow"),
				ParseColor(bar.StartColor, name + ".startColor"),
				bar.StartOpacity,
				ParseColor(bar.EndColor, name + ".endColor"),
				bar.EndOpacity);

	private static SplashColor? ParseColor(string? text, string argument)
	{
		if (text is null)
			return null;

		return SplashColor.TryParse(text, out SplashColor color)
			? color
			: throw new CommandInvalidArgumentsException($"{argument} '{text}' is not a color: give #RRGGBB, #RGB or an HTML color name such as Black.");
	}

	// A name of the enumeration, in any case; a number is not a name.
	private static T? ParseName<T>(string? text, string argument)
		where T : struct, Enum
	{
		if (text is null)
			return null;

		string name = text.Trim();

		return name.Length > 0 && !char.IsAsciiDigit(name[0]) && name[0] != '-' && Enum.TryParse(name, ignoreCase: true, out T value) && Enum.IsDefined(value)
			? value
			: throw new CommandInvalidArgumentsException($"{argument} '{text}' is not one of {string.Join(", ", Enum.GetNames<T>())}.");
	}

	private static void RequireChangeable(ProjectSessionViewModel session, LauncherIconState state)
	{
		if (state.CanChange)
			return;

		throw state.Status switch
		{
			LauncherIconStatus.NoLauncher => GamePageAccess.NoLauncher(session),
			LauncherIconStatus.Unreadable => new CommandUnavailableException($"The launcher of '{session.Name}' is not a program that can be read: it is damaged, or in use."),
			_ => new CommandUnavailableException($"The launcher of '{session.Name}' is signed: another icon would break its signature.")
		};
	}

	private static LauncherIconAnswer DescribeIcon(LauncherIconState state, bool changed)
		=> new(
			changed,
			state.LauncherFile ?? string.Empty,
			state.Status.ToString(),
			[.. state.Images.Where(static image => image.IsSquare).Select(static image => image.Width).Distinct()],
			[.. state.Problems.Select(static problem => problem.Size)],
			state.IsDefault);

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
			LauncherIconFailure.NotReady => "the icon lacks images that cannot be made from a larger one.",
			_ => "the launcher cannot be read."
		};
}
