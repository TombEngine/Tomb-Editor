using Nickelony.Toolkit.Localization;
using Nickelony.Toolkit.QuickPick;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.Recents;

namespace TombIDE.Presentation.Shell.CommandCenter;

/// <summary>
/// The projects mode of the Command Center (<c>project </c>; <c>#</c> is the symbols of the project): the open projects first, the one in front marked, then the recent projects that are not open. Accepting an open project brings it to the
/// front; accepting a recent project opens it (the same two actions as the rows of the list of the logo button).
/// </summary>
public sealed class ProjectsQuickPickProvider : IQuickPickProvider
{
	private const string OpenPrefix = "open:";
	private const string RecentPrefix = "recent:";

	private readonly ShellViewModel _shell;
	private readonly IRecentProjectsStore _recents;
	private readonly IRecentProjectSummaryReader _summaries;
	private readonly Localizer _text;

	/// <summary>
	/// Creates the provider.
	/// </summary>
	/// <param name="shell">The shell whose projects the mode lists and opens.</param>
	/// <param name="recents">The recent projects.</param>
	/// <param name="summaries">Reads the name and the engine of a recent project.</param>
	/// <param name="text">The texts.</param>
	public ProjectsQuickPickProvider(ShellViewModel shell, IRecentProjectsStore recents, IRecentProjectSummaryReader summaries, Localizer text)
	{
		_shell = shell;
		_recents = recents;
		_summaries = summaries;
		_text = text;
	}

	/// <inheritdoc/>
	public string Prefix => CommandCenterModes.Projects;

	/// <inheritdoc/>
	public string Name => _text["TombIDE.Shell.CommandCenter.Projects.Name"];

	/// <inheritdoc/>
	public string Placeholder => _text["TombIDE.Shell.CommandCenter.Projects.Placeholder"];

	/// <inheritdoc/>
	public string EmptyText => _text["TombIDE.Shell.CommandCenter.Projects.Empty"];

	/// <inheritdoc/>
	public string? InitialActiveKey => _shell.ActiveSession is { } active ? OpenPrefix + active.ProjectFile : null;

	/// <inheritdoc/>
	public async Task<IReadOnlyList<QuickPickItem>> GetItemsAsync(QuickPickRequest request, CancellationToken cancellationToken = default)
	{
		var openGroup = new QuickPickGroup("open", _text["TombIDE.Shell.CommandCenter.Projects.Open"]) { Order = 0 };
		var recentGroup = new QuickPickGroup("recent", _text["TombIDE.Shell.CommandCenter.Projects.Recent"]) { Order = 1 };
		var items = new List<QuickPickItem>();

		foreach (ProjectSessionViewModel session in _shell.Sessions)
		{
			items.Add(new QuickPickItem(OpenPrefix + session.ProjectFile, session.Name)
			{
				Description = session.IsActive ? _text["TombIDE.Shell.Switcher.Active"] : session.EngineName,
				Detail = session.Root,
				IconKey = "Actions/play",
				Group = openGroup,
				SearchAliases = [session.Root]
			});
		}

		HashSet<string> open = [.. _shell.Sessions.Select(static session => Path.GetFullPath(session.ProjectFile))];
		IReadOnlyList<RecentProject> recents = await _recents.LoadAsync(cancellationToken).ConfigureAwait(false);

		foreach (RecentProject recent in recents.Where(project => !project.IsMissing() && !open.Contains(Path.GetFullPath(project.ProjectFile))))
		{
			RecentProjectSummary summary = _summaries.Read(recent.ProjectFile);

			items.Add(new QuickPickItem(RecentPrefix + recent.ProjectFile, summary.Name)
			{
				Description = summary.EngineName,
				Detail = recent.Folder,
				IconKey = "Actions/play",
				Group = recentGroup,
				SearchAliases = [recent.Folder]
			});
		}

		return items;
	}

	/// <inheritdoc/>
	public Task AcceptAsync(QuickPickAcceptRequest request, CancellationToken cancellationToken = default)
	{
		string key = request.Item.Key;

		if (key.StartsWith(OpenPrefix, StringComparison.Ordinal))
		{
			ProjectSessionViewModel? session = _shell.Sessions.FirstOrDefault(candidate => candidate.ProjectFile == key[OpenPrefix.Length..]);

			if (session is not null)
				_shell.SwitchTo(session);

			return Task.CompletedTask;
		}

		return key.StartsWith(RecentPrefix, StringComparison.Ordinal) ? _shell.OpenProjectAsync(key[RecentPrefix.Length..]) : Task.CompletedTask;
	}
}
