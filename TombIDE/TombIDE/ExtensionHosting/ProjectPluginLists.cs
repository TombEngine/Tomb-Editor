using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core.PluginManager;
using TombIDE.Extensions;
using TombIDE.Presentation.PluginManager;
using TombIDE.Presentation.Shell;
using TombLib.Extensions.Hosting;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Reads the TRNG plugins of the open projects for all extensions, and tells them of the changes.
/// </summary>
internal sealed class ProjectPluginLists
{
	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ShellViewModel _shell;
	private readonly ProjectOpening _opening;
	private readonly IPluginService _plugins;
	private readonly ExtensionNotices _notices;
	private readonly IUiDispatcher? _dispatcher;
	private readonly NoticeQueue<Guid> _queue;

	/// <summary>
	/// Initializes a new instance of the <see cref="ProjectPluginLists"/> class.
	/// </summary>
	/// <param name="shell">Holds the open projects.</param>
	/// <param name="opening">Finds a project that has started.</param>
	/// <param name="plugins">Lists the plugins.</param>
	/// <param name="notices">Tells the extensions what changed.</param>
	/// <param name="messenger">The messenger of the IDE, which tells of the changes.</param>
	/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
	public ProjectPluginLists(ShellViewModel shell, ProjectOpening opening, IPluginService plugins, ExtensionNotices notices, IMessenger messenger, IUiDispatcher? dispatcher = null)
	{
		_shell = shell;
		_opening = opening;
		_plugins = plugins;
		_notices = notices;
		_dispatcher = dispatcher;
		_queue = new NoticeQueue<Guid>(dispatcher, (project, _) => Raise(new ProjectId(project)));

		messenger.Register<ProjectPluginLists, PluginsChangedMessage>(this, static (lists, message) => lists._queue.Add(message.Session.Id));
	}

	/// <inheritdoc cref="IProjectPlugins.Changed"/>
	public event Func<ProjectPluginsNotice, Task>? Changed;

	/// <inheritdoc cref="IProjectPlugins.ReadAsync"/>
	public Task<ProjectPlugins?> ReadAsync(ProjectId project, CancellationToken cancellationToken = default)
	{
		return _dispatcher.RunAsync(ReadOnUiThreadAsync, cancellationToken);

		async Task<ProjectPlugins?> ReadOnUiThreadAsync()
		{
			if (await _opening.FindStartedAsync(project, cancellationToken).ConfigureAwait(true) is not { } session)
				return null;

			try
			{
				IReadOnlyList<PluginInfo> plugins = await _plugins.ListAsync(() => session.Session.Project, cancellationToken).ConfigureAwait(true);

				return new ProjectPlugins([.. plugins.Select(Copy)]) { Folder = session.Session.Project.PluginsDirectory };
			}
			catch (PluginException exception) when (exception.Problem == PluginProblem.NotSupported)
			{
				return new ProjectPlugins([]);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				s_logger.Warn(exception, "The plugins of {0} could not be listed for an extension.", session.Name);

				return null;
			}
		}
	}

	/// <summary>
	/// Copies a plugin.
	/// </summary>
	/// <param name="plugin">The plugin of Core.</param>
	/// <returns>The copy.</returns>
	public static ProjectPlugin Copy(PluginInfo plugin)
		=> new(plugin.Name, plugin.ScriptName, plugin.DllPath)
		{
			Folder = plugin.FolderPath,
			Description = plugin.Description,
			IsMarkdown = plugin.DescriptionFormat == PluginDescriptionFormat.Markdown,
			IsInEngineFolder = plugin.IsDeployed
		};

	private void Raise(ProjectId project)
	{
		if (_shell.Find(project) is { IsClosing: false })
			_notices.Raise(Changed, new ProjectPluginsNotice(project));
	}
}
