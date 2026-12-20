using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.Commands;
using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Core;
using TombIDE.Core.Projects;
using TombIDE.Presentation.LevelManager;
using TombIDE.Presentation.Shell;

namespace TombIDE.Agent;

/// <summary>
/// Finds the open project that a command of an agent names, waits for it to be ready, and describes it: what the commands of the projects, the levels, the plugins and the game share.
/// </summary>
/// <remarks>
/// A command names a project by the path of its project file or by the name of an open project, and without a name it acts on the project in front. A command that acts on an open project
/// does not show it or change the page in front: the user keeps the window as it is. Opening and creating a project are the exception: the project comes to the front, as one that the user
/// opens does.
/// </remarks>
internal static class AgentProjects
{
	/// <summary>The description of the argument that names a project, the same for every command.</summary>
	public const string ProjectArgument = "The project: the full path of its .trproj file, or the name of an open project. Empty for the project in front of the window.";

	/// <summary>
	/// Finds an open project.
	/// </summary>
	/// <param name="shell">The shell, which holds the open projects.</param>
	/// <param name="project">The path of the project file or the name of an open project, or <see langword="null"/> for the project in front.</param>
	/// <returns>The project.</returns>
	/// <exception cref="CommandUnavailableException">No project is in front, or none is open with that file or name, or it is closing.</exception>
	/// <exception cref="CommandInvalidArgumentsException">The name matches several open projects.</exception>
	public static ProjectSessionViewModel Find(ShellViewModel shell, string? project)
	{
		ProjectSessionViewModel session;

		if (string.IsNullOrWhiteSpace(project))
		{
			session = shell.ActiveSession ?? throw new CommandUnavailableException("No project is in front of the window. Open one with projects.open, or name an open project in the project argument (projects.list lists them).");
		}
		else
		{
			string wanted = project.Trim();
			ProjectSessionViewModel[] matches = ShellViewModel.IsProjectFile(wanted) && Path.IsPathFullyQualified(wanted)
				? [.. shell.Sessions.Where(candidate => FolderPaths.IsSame(candidate.ProjectFile, wanted))]
				: [.. shell.Sessions.Where(candidate => string.Equals(candidate.Name, wanted, StringComparison.OrdinalIgnoreCase))];

			session = matches switch
			{
				[var only] => only,
				[] => throw new CommandUnavailableException($"No open project is '{wanted}'. Open it with projects.open, or see projects.list for the open projects."),
				_ => throw new CommandInvalidArgumentsException($"Several open projects are called '{wanted}'. Name the project by the full path of its .trproj file.")
			};
		}

		return session.IsClosing ? throw new CommandUnavailableException($"The project '{session.Name}' is closing.") : session;
	}

	/// <summary>
	/// Finds an open project and waits until it has started: its studio answers the requests about the scripts only then.
	/// </summary>
	/// <param name="shell">The shell, which holds the open projects.</param>
	/// <param name="project">The path of the project file or the name of an open project, or <see langword="null"/> for the project in front.</param>
	/// <param name="cancellationToken">A token that cancels the wait.</param>
	/// <returns>The project.</returns>
	/// <exception cref="CommandUnavailableException">The project is not open, or it closed while it started.</exception>
	public static async Task<ProjectSessionViewModel> FindStartedAsync(ShellViewModel shell, string? project, CancellationToken cancellationToken)
	{
		ProjectSessionViewModel session = Find(shell, project);

		await WhenStartedAsync(session, cancellationToken).ConfigureAwait(true);

		return session.IsClosing ? throw new CommandUnavailableException($"The project '{session.Name}' closed while it opened.") : session;
	}

	/// <summary>
	/// Waits until a session has started: its files are made and its studio runs.
	/// </summary>
	/// <param name="session">The session.</param>
	/// <param name="cancellationToken">A token that cancels the wait.</param>
	/// <returns>A task that ends when the session is no longer starting.</returns>
	public static async Task WhenStartedAsync(ProjectSessionViewModel session, CancellationToken cancellationToken)
	{
		if (!session.IsStarting)
			return;

		var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
		{
			if (e.PropertyName == nameof(ProjectSessionViewModel.IsStarting) && !session.IsStarting)
				_ = started.TrySetResult();
		}

		session.PropertyChanged += OnPropertyChanged;

		try
		{
			// The start may have ended between the first check and the subscription.
			if (session.IsStarting)
				await started.Task.WaitAsync(cancellationToken).ConfigureAwait(true);
		}
		finally
		{
			session.PropertyChanged -= OnPropertyChanged;
		}
	}

	/// <summary>
	/// Refuses a change while a page of the project runs an operation (an engine update, an archive, a level that the user creates) or the levels are being built, as the pages of the user do.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <param name="allowWhileBuilding">Whether the change may run while the levels are built.</param>
	/// <exception cref="CommandUnavailableException">The project is busy.</exception>
	public static void RequireIdle(ProjectSessionViewModel session, bool allowWhileBuilding = false)
	{
		if (!session.CanLeaveCurrentPage)
			throw new CommandUnavailableException($"The project '{session.Name}' is busy with an operation of the page '{session.CurrentPage?.Title}'. Wait for it to end, then try again.");

		if (!allowWhileBuilding && IsBuilding(session))
			throw new CommandUnavailableException($"The levels of '{session.Name}' are being built. Wait for the build to end (levels.build answers when it ends), then try again.");
	}

	/// <summary>
	/// Tells whether the levels of a project are being built now.
	/// </summary>
	/// <param name="session">The project.</param>
	/// <returns><see langword="true"/> while a build runs or waits.</returns>
	public static bool IsBuilding(ProjectSessionViewModel session)
	{
		BuildRunningRequest request = session.Messenger.Send(new BuildRunningRequest(session.Session));

		return request.HasReceivedResponse && request.Response;
	}

	/// <summary>
	/// Makes the fingerprint of a project: what its project file says (the name, the engine, the folders, the languages and the levels with their folders and files), so an agent can tell whether
	/// the project changed since it read it.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <returns>16 hexadecimal digits.</returns>
	public static string Fingerprint(Project project)
	{
		ProjectDocument document = project.Document;
		var text = new StringBuilder();

		_ = text.Append(project.FilePath).Append('\n').Append(document.Name).Append('\n').Append(document.Engine).Append('\n')
			.Append(document.LevelsFolder).Append('\n').Append(document.ScriptFolder).Append('\n').Append(document.PluginsFolder).Append('\n')
			.Append(document.DefaultLanguage).Append('\n').AppendJoin('|', document.Languages).Append('\n');

		foreach (LevelEntry level in document.Levels)
			_ = text.Append(level.Name).Append('|').Append(level.Folder).Append('|').Append(level.StartupFile).Append('\n');

		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())), 0, 8);
	}

	/// <summary>
	/// Writes a path relative to a folder when it is inside it, or as it is.
	/// </summary>
	/// <param name="folder">The folder.</param>
	/// <param name="path">The path.</param>
	/// <returns>The relative path, or the full path of a path outside the folder.</returns>
	public static string Relative(string folder, string path)
	{
		string relative = Path.GetRelativePath(folder, path);

		return relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative) ? path : relative;
	}

	/// <summary>
	/// Checks that a path that an agent gave is a full path: a relative path would be read against the folder of the program, which the agent cannot know.
	/// </summary>
	/// <param name="path">The path.</param>
	/// <param name="argument">The name of the argument, for the message.</param>
	/// <returns>The full path.</returns>
	/// <exception cref="CommandInvalidArgumentsException">The path is empty or not a full path.</exception>
	public static string RequireFullPath(string? path, string argument)
	{
		if (string.IsNullOrWhiteSpace(path))
			throw new CommandInvalidArgumentsException($"The argument {argument} is empty.");

		string trimmed = path.Trim();

		if (!Path.IsPathFullyQualified(trimmed))
			throw new CommandInvalidArgumentsException($"The argument {argument} must be a full path (such as C:\\Projects\\My Game), not '{trimmed}'.");

		try
		{
			return Path.GetFullPath(trimmed);
		}
		catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
		{
			throw new CommandInvalidArgumentsException($"The argument {argument} is not a valid path: {exception.Message}", exception);
		}
	}
}
