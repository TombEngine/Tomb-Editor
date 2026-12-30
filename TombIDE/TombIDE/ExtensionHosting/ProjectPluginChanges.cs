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
		RequireFullPath(source, nameof(source));

		return dispatcher.RunAsync(CheckAsync, cancellationToken);

		async Task<PluginOutcome> CheckAsync()
		{
			if (await opening.FindStartedAsync(project, cancellationToken).ConfigureAwait(true) is not { } session)
				return Refuse(new ProjectRefusal(RefusalKind.NothingOpen, text["TombIDE.Shell.Extensions.NotOpen"]));

			return await TryAsync(async () =>
			{
				Candidate found = await FindCandidateAsync(session, source, cancellationToken).ConfigureAwait(true);

				return Answer(OutcomeKind.Done, found.ScriptName, found.Installed);
			}).ConfigureAwait(true);
		}
	}

	/// <inheritdoc/>
	public Task<PluginOutcome> InstallAsync(ProjectId project, string source, CancellationToken cancellationToken = default)
	{
		RequireFullPath(source, nameof(source));

		return dispatcher.RunAsync(() => ChangeAsync(project, session => InstallAsync(session, source, cancellationToken), cancellationToken), cancellationToken);
	}

	/// <inheritdoc/>
	public Task<PluginOutcome> RemoveAsync(ProjectId project, string folder, CancellationToken cancellationToken = default)
	{
		RequireFullPath(folder, nameof(folder));

		return dispatcher.RunAsync(() => ChangeAsync(project, session => RemoveAsync(session, folder, cancellationToken), cancellationToken), cancellationToken);
	}

	private static void RequireFullPath(string path, string argument)
	{
		if (!Path.IsPathFullyQualified(path))
			throw new ArgumentException("The path " + path + " is not a full path.", argument);
	}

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

		if (await FindRefusalAsync(session, cancellationToken).ConfigureAwait(true) is { } refusal)
			return Refuse(refusal, candidate.ScriptName, before);

		string question = text.Format(Texts + "Install", extension.Name, candidate.ScriptName, session.Name)
			+ "\n\n" + source
			+ (before is null ? string.Empty : "\n\n" + text.Format(Texts + "Replaces", before.Name))
			+ "\n\n" + text[Texts + "Trust"];

		if (!await prompts.ConfirmAsync(text[Texts + "InstallTitle"], question, text[Texts + "InstallButton"], text[PageTexts + "Remove.Cancel"]).ConfigureAwait(true))
			return Refuse(new ProjectRefusal(RefusalKind.Declined, text.Format(Texts + "NotInstalled", candidate.ScriptName)), candidate.ScriptName, before);

		// The user agreed to the plugin that the question named.
		if ((await FindCandidateAsync(session, source, cancellationToken).ConfigureAwait(true)).ScriptName != candidate.ScriptName)
			return Refuse(new ProjectRefusal(RefusalKind.Changed, text.Format(Texts + "SourceChanged", source)), candidate.ScriptName, before);

		if (await FindRefusalAsync(session, cancellationToken).ConfigureAwait(true) is { } later)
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

			// The files of an older version are replaced one by one, and another try finishes the update.
			if (before is not null && exception is PluginException { Problem: PluginProblem.InstallFailed or PluginProblem.FileBlocked, Detail: { } place } && FolderPaths.IsSame(place, before.FolderPath))
			{
				failure = failure with { Reason = failure.Reason + " " + text.Format(Texts + "LeftPartly", before.Name) };

				await PluginSteps.FollowAsync(session, before.FolderPath, CancellationToken.None).ConfigureAwait(true);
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

		if (await FindRefusalAsync(session, cancellationToken).ConfigureAwait(true) is { } refusal)
			return Refuse(refusal, plugin.ScriptName, plugin);

		string question = text.Format(Texts + "Remove", extension.Name, session.Name) + "\n\n" + text.Format(PageTexts + "Remove.Message", plugin.Name);

		if (!await prompts.ConfirmAsync(text[PageTexts + "Remove.Title"], question, text[PageTexts + "Remove.ConfirmButton"], text[PageTexts + "Remove.Cancel"]).ConfigureAwait(true))
			return Refuse(new ProjectRefusal(RefusalKind.Declined, text.Format(Texts + "NotRemoved", plugin.Name)), plugin.ScriptName, plugin);

		// The user agreed to the plugin that the question named, and the folder can have another one by now.
		if (await FindInstalledAsync(session, folder, cancellationToken).ConfigureAwait(true) is not { } current || current.ScriptName != plugin.ScriptName)
			return Refuse(new ProjectRefusal(RefusalKind.NotPossible, text.Format(Texts + "NoSuchPlugin", folder)));

		if (await FindRefusalAsync(session, cancellationToken).ConfigureAwait(true) is { } later)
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
			if (wasInEngine && !File.Exists(library) && await PutBackAsync(session).ConfigureAwait(true) is { } left)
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

	private async Task<string?> PutBackAsync(ProjectSessionViewModel session)
	{
		try
		{
			_ = await plugins.DeployAsync(() => session.Session.Project, CancellationToken.None).ConfigureAwait(true);

			return null;
		}
		catch (Exception exception) when (IsFailure(exception))
		{
			s_logger.Warn(exception, "The library of a plugin of {0} could not go back to the engine folder.", session.Name);

			return text.Format(Texts + "LeftUndeployed", _errors.Describe(exception));
		}
	}

	// What the source has, and the plugin of the project that an install would replace: an install goes into the folder that has the name of the library.
	private async Task<Candidate> FindCandidateAsync(ProjectSessionViewModel session, string path, CancellationToken cancellationToken)
	{
		Project project = session.Session.Project;

		// The source can be on a slow drive.
		bool isFolder = await Task.Run(() => Directory.Exists(path), cancellationToken).ConfigureAwait(true);
		var source = new PluginSource(path, isFolder ? PluginSourceKind.Folder : PluginSourceKind.Archive);
		string scriptName = Path.GetFileNameWithoutExtension(await plugins.FindLibraryAsync(project, source, cancellationToken).ConfigureAwait(true));

		return new Candidate(source, scriptName, await FindInstalledAsync(session, Path.Combine(project.PluginsDirectory ?? string.Empty, scriptName), cancellationToken).ConfigureAwait(true));
	}

	private async Task<PluginInfo?> FindInstalledAsync(ProjectSessionViewModel session, string folder, CancellationToken cancellationToken)
	{
		IReadOnlyList<PluginInfo> installed = await plugins.ListAsync(() => session.Session.Project, cancellationToken).ConfigureAwait(true);

		return installed.FirstOrDefault(plugin => FolderPaths.IsSame(plugin.FolderPath, folder));
	}

	// The game holds the libraries, and the user sees the project that a question is about. It is asked again after the question; nothing may be awaited between it and the change.
	private async Task<ProjectRefusal?> FindRefusalAsync(ProjectSessionViewModel session, CancellationToken cancellationToken)
	{
		string root = session.Session.Project.Root;

		if (await Task.Run(() => probe.FindRunning(root).Count > 0, cancellationToken).ConfigureAwait(true))
			return new ProjectRefusal(RefusalKind.Busy, text.Format("TombIDE.Shell.Extensions.GameRuns", session.Name));

		return opening.FindChangeRefusal(session) ?? opening.BringToFront(session);
	}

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

		RefusalKind kind = exception is PluginException { Problem: PluginProblem.NotSupported or PluginProblem.NoLibrary or PluginProblem.SeveralLibraries or PluginProblem.UnsafeArchive }
			? RefusalKind.NotPossible
			: RefusalKind.Failed;

		return new ProjectRefusal(kind, _errors.Describe(exception));
	}

	private static PluginOutcome Refuse(ProjectRefusal refusal, string? scriptName = null, PluginInfo? plugin = null)
		=> refusal.On(Answer(OutcomeKind.Refused, scriptName, plugin));

	private static PluginOutcome Answer(OutcomeKind kind, string? scriptName, PluginInfo? plugin)
		=> new(kind) { ScriptName = scriptName, Plugin = plugin is null ? null : ProjectPluginLists.Copy(plugin) };

	private sealed record Candidate(PluginSource Source, string ScriptName, PluginInfo? Installed);
}
