using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Localization;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core;
using TombIDE.Core.EngineUpdate;
using TombIDE.Core.PluginManager;
using TombIDE.Core.Projects;
using TombIDE.Extensions;
using TombIDE.Presentation.PluginManager;
using TombIDE.Presentation.Shell;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Reads, installs and removes the TRNG plugins of the open projects for one extension, with the service of the Plugin Manager. The user is asked before each change.
/// </summary>
/// <param name="extension">The extension, which the questions name.</param>
/// <param name="lists">Reads the plugins and tells what changes.</param>
/// <param name="opening">Finds the project and knows what it is in the middle of.</param>
/// <param name="plugins">Makes the changes.</param>
/// <param name="probe">Finds the games that run in a folder.</param>
/// <param name="prompts">Asks the user.</param>
/// <param name="text">The texts.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
internal sealed class ProjectPluginChanges(
	ExtensionManifest extension,
	ProjectPluginLists lists,
	ProjectOpening opening,
	IPluginService plugins,
	IGameProcessProbe probe,
	IShellPrompts prompts,
	Localizer text,
	IUiDispatcher? dispatcher = null) : IProjectPlugins
{
	private const string Texts = "TombIDE.Shell.Extensions.Plugins.";
	private const string PageTexts = "TombIDE.Shell.PluginManager.";

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly PluginErrorText _errors = new(text);

	/// <inheritdoc/>
	public event Func<ProjectPluginsNotice, Task>? Changed
	{
		add => lists.Changed += value;
		remove => lists.Changed -= value;
	}

	/// <inheritdoc/>
	public Task<ProjectPlugins?> ReadAsync(ProjectId project, CancellationToken cancellationToken = default)
		=> lists.ReadAsync(project, cancellationToken);

	/// <inheritdoc/>
	public Task<PluginOutcome> CheckInstallAsync(ProjectId project, string source, CancellationToken cancellationToken = default)
	{
		string path = GetFullPath(source, nameof(source));

		return dispatcher.RunAsync(CheckAsync, cancellationToken);

		async Task<PluginOutcome> CheckAsync()
		{
			if (await opening.FindStartedAsync(project, cancellationToken).ConfigureAwait(true) is not { } session)
				return Refuse(new ProjectRefusal(RefusalKind.NothingOpen, text["TombIDE.Shell.Extensions.NotOpen"]));

			return await TryAsync(async () =>
			{
				Candidate found = await FindCandidateAsync(session, path, cancellationToken).ConfigureAwait(true);

				return Answer(OutcomeKind.Done, found.ScriptName, found.Installed);
			}).ConfigureAwait(true);
		}
	}

	/// <inheritdoc/>
	public Task<PluginOutcome> InstallAsync(ProjectId project, string source, CancellationToken cancellationToken = default)
	{
		string path = GetFullPath(source, nameof(source));

		return dispatcher.RunAsync(() => ChangeAsync(project, session => InstallAsync(session, path, cancellationToken), cancellationToken), cancellationToken);
	}

	/// <inheritdoc/>
	public Task<PluginOutcome> RemoveAsync(ProjectId project, string folder, CancellationToken cancellationToken = default)
	{
		string path = GetFullPath(folder, nameof(folder));

		return dispatcher.RunAsync(() => ChangeAsync(project, session => RemoveAsync(session, path, cancellationToken), cancellationToken), cancellationToken);
	}

	// The user reads the path in the question, so it is the real one, without "..".
	private static string GetFullPath(string path, string argument)
		=> Path.IsPathFullyQualified(path) ? Path.GetFullPath(path) : throw new ArgumentException("The path " + path + " is not a full path.", argument);

	private async Task<PluginOutcome> ChangeAsync(ProjectId project, Func<ProjectSessionViewModel, Task<PluginOutcome>> change, CancellationToken cancellationToken)
	{
		(ProjectSessionViewModel? found, ProjectRefusal? refusal) = await opening.FindForChangeAsync(project, cancellationToken).ConfigureAwait(true);

		return found is not { } session || refusal is not null
			? Refuse(refusal!)
			: await TryAsync(() => change(session)).ConfigureAwait(true);
	}

	private async Task<PluginOutcome> InstallAsync(ProjectSessionViewModel session, string source, CancellationToken cancellationToken)
	{
		Candidate candidate = await FindCandidateAsync(session, source, cancellationToken).ConfigureAwait(true);
		PluginInfo? before = candidate.Installed;

		if ((await FindGameRefusalAsync(session, cancellationToken).ConfigureAwait(true) ?? FindRefusal(session)) is { } refusal)
			return Refuse(refusal, candidate.ScriptName, before);

		string question = text.Format(Texts + "Install", extension.Name, candidate.ScriptName, session.Name)
			+ "\n\n" + source
			+ (candidate.ReplacesFolder ? "\n\n" + (before is null ? text.Format(Texts + "ReplacesFolder", candidate.Folder) : text.Format(Texts + "Replaces", before.Name)) : string.Empty)
			+ "\n\n" + text[Texts + "Trust"];

		if (!await prompts.ConfirmAsync(text[Texts + "InstallTitle"], question, text[Texts + "InstallButton"], text[PageTexts + "Remove.Cancel"]).ConfigureAwait(true))
			return Refuse(new ProjectRefusal(RefusalKind.Declined, text.Format(Texts + "NotInstalled", candidate.ScriptName)), candidate.ScriptName, before);

		if ((await FindGameRefusalAsync(session, cancellationToken).ConfigureAwait(true) ?? FindRefusal(session)) is { } later)
			return Refuse(later, candidate.ScriptName, before);

		using IDisposable operation = session.BeginOperation(text["TombIDE.Shell.Modes.Plugins.Title"]);
		PluginInstallResult result;

		try
		{
			result = await plugins.InstallAsync(() => session.Session.Project, candidate.Source, progress: null, cancellationToken).ConfigureAwait(true);
		}
		catch (Exception exception) when (IsFailure(exception))
		{
			ProjectRefusal failure = Describe(exception);

			// The files of a folder that was there are replaced one by one, and another try finishes the work. A new folder is taken away again.
			if (candidate.ReplacesFolder && exception is PluginException { Problem: PluginProblem.InstallFailed or PluginProblem.FileBlocked, Detail: { } place } && FolderPaths.IsSame(place, candidate.Folder))
			{
				failure = failure with { Reason = failure.Reason + " " + text.Format(Texts + "LeftPartly", before?.Name ?? candidate.ScriptName) };

				await PluginSteps.FollowAsync(session, candidate.Folder, CancellationToken.None).ConfigureAwait(true);
			}

			return Refuse(failure, candidate.ScriptName, before);
		}

		s_logger.Info("The extension {0} installed the plugin {1} into {2}.", extension.Id, result.Plugin.Name, session.Name);

		// The project is changed: what comes now neither is canceled nor hides the answer.
		List<string> warnings = [];

		if (result.DeployWarning is { } warning)
			warnings.Add(text.Format(PageTexts + "Install.Status.InstalledNotDeployed", result.Plugin.Name, warning));

		if (await AddToScriptsAsync(session, result).ConfigureAwait(true) is { } problem)
			warnings.Add(problem);

		await PluginSteps.FollowAsync(session, result.Plugin.FolderPath, CancellationToken.None).ConfigureAwait(true);

		return Answer(OutcomeKind.Done, result.Plugin.ScriptName, result.Plugin) with { Warnings = warnings };
	}

	private async Task<string?> AddToScriptsAsync(ProjectSessionViewModel session, PluginInstallResult result)
	{
		if (session.Studio is null)
			return text.Format(PageTexts + "Install.RegisterFailed", result.Plugin.Name, text.Format("TombIDE.Shell.Extensions.NoScriptEditor", session.Name));

		try
		{
			await session.ScriptRequests.AddPluginAsync(result.Script, CancellationToken.None).ConfigureAwait(true);

			return null;
		}
		catch (Exception exception)
		{
			s_logger.Warn(exception, "The scripts of {0} did not take the plugin {1}.", session.Name, result.Plugin.Name);

			return text.Format(PageTexts + "Install.RegisterFailed", result.Plugin.Name, exception.Message);
		}
	}

	private async Task<PluginOutcome> RemoveAsync(ProjectSessionViewModel session, string folder, CancellationToken cancellationToken)
	{
		if (await FindInstalledAsync(session, folder, cancellationToken).ConfigureAwait(true) is not { } plugin)
			return Refuse(new ProjectRefusal(RefusalKind.NotPossible, text.Format(Texts + "NoSuchPlugin", folder)));

		if ((await FindGameRefusalAsync(session, cancellationToken).ConfigureAwait(true) ?? FindRefusal(session)) is { } refusal)
			return Refuse(refusal, plugin.ScriptName, plugin);

		string question = text.Format(Texts + "Remove", extension.Name, session.Name) + "\n\n" + text.Format(PageTexts + "Remove.Message", plugin.Name) + "\n\n" + plugin.FolderPath;

		if (!await prompts.ConfirmAsync(text[PageTexts + "Remove.Title"], question, text[PageTexts + "Remove.ConfirmButton"], text[PageTexts + "Remove.Cancel"]).ConfigureAwait(true))
			return Refuse(new ProjectRefusal(RefusalKind.Declined, text.Format(Texts + "NotRemoved", plugin.Name)), plugin.ScriptName, plugin);

		// The user agreed to the plugin that the question named, and the folder can have another one by now.
		if (await FindInstalledAsync(session, folder, cancellationToken).ConfigureAwait(true) is not { } current || current.ScriptName != plugin.ScriptName)
			return Refuse(new ProjectRefusal(RefusalKind.NotPossible, text.Format(Texts + "NoSuchPlugin", folder)));

		if ((await FindGameRefusalAsync(session, cancellationToken).ConfigureAwait(true) ?? FindRefusal(session)) is { } later)
			return Refuse(later, plugin.ScriptName, plugin);

		using IDisposable operation = session.BeginOperation(text["TombIDE.Shell.Modes.Plugins.Title"]);
		string library = Path.Combine(session.Session.Project.EngineRoot, plugin.DllFileName);
		bool wasInEngine = File.Exists(library);
		PluginRemoveResult result;

		try
		{
			result = await plugins.RemoveAsync(() => session.Session.Project, plugin, cancellationToken).ConfigureAwait(true);
		}
		catch (Exception exception) when (IsFailure(exception))
		{
			ProjectRefusal failure = Describe(exception);

			// The library leaves the engine folder first, and the game needs it as long as the plugin stays.
			if (wasInEngine && !File.Exists(library) && await PutBackAsync(session, library).ConfigureAwait(true) is { } left)
				failure = failure with { Reason = failure.Reason + " " + left };

			await PluginSteps.FollowAsync(session, plugin.FolderPath, CancellationToken.None).ConfigureAwait(true);

			return Refuse(failure, plugin.ScriptName, plugin);
		}

		s_logger.Info("The extension {0} removed the plugin {1} from {2}.", extension.Id, plugin.Name, session.Name);

		await PluginSteps.FollowAsync(session, select: null, CancellationToken.None).ConfigureAwait(true);

		return Answer(OutcomeKind.Done, plugin.ScriptName, plugin) with
		{
			Warnings = result.DeployWarning is { } warning ? [text.Format(PageTexts + "Remove.StatusNotDeployed", plugin.Name, warning)] : []
		};
	}

	// Tells what is missing afterwards. All plugins are deployed again, and what fails can be another part of that.
	private async Task<string?> PutBackAsync(ProjectSessionViewModel session, string library)
	{
		try
		{
			_ = await plugins.DeployAsync(() => session.Session.Project, CancellationToken.None).ConfigureAwait(true);

			return null;
		}
		catch (Exception exception) when (IsFailure(exception))
		{
			s_logger.Warn(exception, "The plugins of {0} could not be deployed again after a plugin was not removed.", session.Name);

			return File.Exists(library) ? null : text.Format(Texts + "LeftUndeployed", _errors.Describe(exception));
		}
	}

	// What the source has, and what an install would replace: it goes into the folder that has the name of the library, over what is there, also when that is no plugin.
	private async Task<Candidate> FindCandidateAsync(ProjectSessionViewModel session, string path, CancellationToken cancellationToken)
	{
		Project project = session.Session.Project;

		// The source can be on a slow drive.
		bool isFolder = await Task.Run(() => Directory.Exists(path), cancellationToken).ConfigureAwait(true);
		var source = new PluginSource(path, isFolder ? PluginSourceKind.Folder : PluginSourceKind.Archive);
		string library = await plugins.FindLibraryAsync(project, source, cancellationToken).ConfigureAwait(true);
		string scriptName = Path.GetFileNameWithoutExtension(library);
		string folder = Path.Combine(project.PluginsDirectory ?? string.Empty, scriptName);
		PluginInfo? installed = await FindInstalledAsync(session, folder, cancellationToken).ConfigureAwait(true);
		bool replacesFolder = installed is not null || await Task.Run(() => Directory.Exists(folder), cancellationToken).ConfigureAwait(true);

		return new Candidate(source with { ExpectedLibrary = library }, scriptName, folder, replacesFolder, installed);
	}

	private async Task<PluginInfo?> FindInstalledAsync(ProjectSessionViewModel session, string folder, CancellationToken cancellationToken)
	{
		IReadOnlyList<PluginInfo> installed = await plugins.ListAsync(() => session.Session.Project, cancellationToken).ConfigureAwait(true);

		return installed.FirstOrDefault(plugin => FolderPaths.IsSame(plugin.FolderPath, folder));
	}

	// The game holds the libraries.
	private async Task<ProjectRefusal?> FindGameRefusalAsync(ProjectSessionViewModel session, CancellationToken cancellationToken)
	{
		string root = session.Session.Project.Root;

		return await Task.Run(() => probe.FindRunning(root).Count > 0, cancellationToken).ConfigureAwait(true)
			? new ProjectRefusal(RefusalKind.Busy, text.Format("TombIDE.Shell.Extensions.GameRuns", session.Name))
			: null;
	}

	// The user sees the project that a question is about. This is the last look before the question and before the change: nothing may be awaited after it, also no method that ends with it,
	// because another extension can ask or begin meanwhile.
	private ProjectRefusal? FindRefusal(ProjectSessionViewModel session)
		=> opening.FindChangeRefusal(session) ?? opening.BringToFront(session);

	private async Task<PluginOutcome> TryAsync(Func<Task<PluginOutcome>> work)
	{
		try
		{
			return await work().ConfigureAwait(true);
		}
		catch (Exception exception) when (IsFailure(exception))
		{
			return Refuse(Describe(exception));
		}
	}

	private static bool IsFailure(Exception exception)
		=> exception is PluginException or IOException or UnauthorizedAccessException;

	private ProjectRefusal Describe(Exception exception)
	{
		s_logger.Warn(exception, "The plugins of a project could not be changed for the extension {0}.", extension.Id);

		RefusalKind kind = (exception as PluginException)?.Problem switch
		{
			PluginProblem.NotSupported or PluginProblem.NoLibrary or PluginProblem.SeveralLibraries or PluginProblem.UnsafeArchive => RefusalKind.NotPossible,
			PluginProblem.SourceChanged => RefusalKind.Changed,
			_ => RefusalKind.Failed
		};

		return new ProjectRefusal(kind, _errors.Describe(exception));
	}

	private static PluginOutcome Refuse(ProjectRefusal refusal, string? scriptName = null, PluginInfo? plugin = null)
		=> refusal.On(Answer(OutcomeKind.Refused, scriptName, plugin));

	private static PluginOutcome Answer(OutcomeKind kind, string? scriptName, PluginInfo? plugin)
		=> new(kind) { ScriptName = scriptName, Plugin = plugin is null ? null : ProjectPluginLists.Copy(plugin) };

	private sealed record Candidate(PluginSource Source, string ScriptName, string Folder, bool ReplacesFolder, PluginInfo? Installed);
}
