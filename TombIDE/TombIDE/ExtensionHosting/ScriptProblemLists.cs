using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.Localization;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.Extensions;
using TombIDE.Presentation.Shell;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.Studio;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Threading;
using StudioProblem = TombLib.Scripting.Building.ScriptProblem;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Holds the lines that the extensions have in the Problems lists, and tells the extensions of the changes of the lists.
/// </summary>
/// <remarks>
/// The lines are kept here, so they can be set before the script editor of a project has started, and are there again in the next one after a folder of the project was moved.
/// </remarks>
internal sealed class ScriptProblemLists
{
	private readonly ShellViewModel _shell;
	private readonly OpenStudios _studios;
	private readonly ExtensionNotices _notices;
	private readonly IUiDispatcher? _dispatcher;
	private readonly NoticeQueue<Guid> _queue;
	private readonly Localizer _text;
	private readonly Dictionary<(ProjectId Project, string ExtensionId), (string Source, string ScriptFolder, IReadOnlyList<StudioProblem> Problems)> _lines = [];

	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptProblemLists"/> class.
	/// </summary>
	/// <param name="shell">Holds the open projects.</param>
	/// <param name="studios">Finds the script editors.</param>
	/// <param name="notices">Tells the extensions what changed.</param>
	/// <param name="text">The texts.</param>
	/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
	public ScriptProblemLists(ShellViewModel shell, OpenStudios studios, ExtensionNotices notices, Localizer text, IUiDispatcher? dispatcher = null)
	{
		_shell = shell;
		_studios = studios;
		_notices = notices;
		_text = text;
		_dispatcher = dispatcher;
		_queue = new NoticeQueue<Guid>(dispatcher, (project, _) => Raise(new ProjectId(project)));

		studios.Follow(Attach);
	}

	/// <summary>Raised when the list of a project is different.</summary>
	public event Func<ScriptEditorNotice, Task>? Changed;

	/// <summary>
	/// Reads the list of a project.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="limit">The longest wait for the languages, or <see langword="null"/> for the usual one.</param>
	/// <param name="cancellationToken">Cancels the wait for the languages.</param>
	/// <returns>The problems, or <see langword="null"/> when the project is not open.</returns>
	public Task<ScriptProblems?> ReadAsync(ProjectId project, TimeSpan? limit, CancellationToken cancellationToken)
		=> _dispatcher.RunAsync(
			async () =>
			{
				if (_shell.Find(project) is not { } session || await _studios.StartAsync(session, cancellationToken).ConfigureAwait(true) is not { } studio)
					return null;

				StudioProblemList list = await studio.Problems.ReadAsync(limit, cancellationToken).ConfigureAwait(true);

				return new ScriptProblems([.. list.Problems.Select(ScriptCopies.Copy)], list.IsComplete) { Unchecked = list.Unchecked };
			},
			cancellationToken);

	/// <summary>
	/// Checks script files.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <param name="fileNames">The files.</param>
	/// <param name="limit">The longest wait.</param>
	/// <param name="cancellationToken">Cancels the check.</param>
	/// <returns>The result, or <see langword="null"/> when the project is not open.</returns>
	public Task<ScriptCheck?> CheckAsync(ProjectId project, IReadOnlyList<string> fileNames, TimeSpan limit, CancellationToken cancellationToken)
		=> _dispatcher.RunAsync(
			async () =>
			{
				if (_shell.Find(project) is not { } session || await _studios.StartAsync(session, cancellationToken).ConfigureAwait(true) is not { } studio)
					return null;

				StudioScriptCheck check = await studio.Problems.CheckAsync(fileNames, limit, cancellationToken).ConfigureAwait(true);

				return new ScriptCheck([.. check.Problems.Select(ScriptCopies.Copy)])
				{
					Unchecked = [.. check.Unchecked.Select(static file => new UncheckedScript(file.Path, ScriptCopies.ToReason(file.Reason)))]
				};
			},
			cancellationToken);

	/// <summary>
	/// Replaces the lines of an extension.
	/// </summary>
	/// <param name="extension">The extension.</param>
	/// <param name="project">The project.</param>
	/// <param name="problems">The lines.</param>
	/// <returns><see langword="false"/> when the project is not open.</returns>
	public bool Set(ExtensionManifest extension, ProjectId project, IReadOnlyList<ScriptProblem> problems)
	{
		bool isOpen = false;

		_dispatcher.RunOnUiThread(() =>
		{
			if (_shell.Find(project) is not { IsClosing: false } session)
				return;

			string folder = session.Session.Project.ScriptDirectory;

			// The list has sources of its own, whose names an extension could have too.
			string source = _text.Format("TombIDE.Shell.Extensions.ProblemSource", extension.Name);
			StudioProblem[] lines = [.. problems.Select(problem => ScriptCopies.ToStudioProblem(problem, problem.FileName is { } name ? Path.GetFullPath(name, folder) : null, source))];

			isOpen = true;

			// What belongs to projects that were closed goes with the next change.
			foreach ((ProjectId, string) closed in _lines.Keys.Where(line => _shell.Find(line.Project) is null).ToArray())
				_ = _lines.Remove(closed);

			_lines[(project, extension.Id)] = (source, folder, lines);

			if (_studios.FindStarted(project) is { } studio)
				Show(project, source, studio.Problems);
		});

		return isOpen;
	}

	private void Attach(ProjectId project, IStudioAccess studio)
	{
		IStudioProblems problems = studio.Problems;

		if (_shell.Find(project) is { } session)
			FollowScripts(project, session.Session.Project.ScriptDirectory);

		foreach (string source in _lines.Where(line => line.Key.Project == project).Select(static line => line.Value.Source).Distinct().ToArray())
			Show(project, source, problems);

		problems.Changed += (_, _) => _queue.Add(project.Value);
	}

	// The script folder can have moved with the project since the lines were set, and the files are in the new one now.
	private void FollowScripts(ProjectId project, string folder)
	{
		foreach (((ProjectId, string) key, (string source, string former, IReadOnlyList<StudioProblem> problems)) in _lines.Where(line => line.Key.Project == project && line.Value.ScriptFolder != folder).ToArray())
			_lines[key] = (source, folder, [.. problems.Select(problem => problem with { FilePath = Move(problem.FilePath, former, folder) })]);

		static string? Move(string? file, string from, string to)
			=> file is not null && Path.GetRelativePath(from, file) is var relative && !Path.IsPathRooted(relative) && !relative.StartsWith("..", StringComparison.Ordinal) ? Path.Combine(to, relative) : file;
	}

	// Two extensions can have the same name, and neither takes out the lines of the other.
	private void Show(ProjectId project, string source, IStudioProblems problems)
		=> problems.Set(source, [.. _lines.Where(line => line.Key.Project == project && line.Value.Source == source).SelectMany(static line => line.Value.Problems)]);

	private void Raise(ProjectId project)
	{
		if (_shell.Find(project) is { IsClosing: false })
			_notices.Raise(Changed, new ScriptEditorNotice(project));
	}
}

/// <summary>
/// Gives the Problems lists to one extension.
/// </summary>
/// <param name="extension">The extension.</param>
/// <param name="lists">The lists.</param>
internal sealed class ExtensionScriptProblems(ExtensionManifest extension, ScriptProblemLists lists) : IScriptProblems
{
	/// <inheritdoc/>
	public event Func<ScriptEditorNotice, Task>? Changed
	{
		add => lists.Changed += value;
		remove => lists.Changed -= value;
	}

	/// <inheritdoc/>
	public Task<ScriptProblems?> ReadAsync(ProjectId project, CancellationToken cancellationToken = default)
		=> lists.ReadAsync(project, limit: null, cancellationToken);

	/// <inheritdoc/>
	public Task<ScriptProblems?> ReadAsync(ProjectId project, TimeSpan limit, CancellationToken cancellationToken = default)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(limit, TimeSpan.Zero);

		return lists.ReadAsync(project, limit, cancellationToken);
	}

	/// <inheritdoc/>
	public Task<ScriptCheck?> CheckAsync(ProjectId project, IReadOnlyList<string> fileNames, TimeSpan limit, CancellationToken cancellationToken = default)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(limit, TimeSpan.Zero);

		// The extension can change its list while the script editor starts.
		return lists.CheckAsync(project, [.. fileNames], limit, cancellationToken);
	}

	/// <inheritdoc/>
	public bool Set(ProjectId project, IReadOnlyList<ScriptProblem> problems)
		=> lists.Set(extension, project, problems);
}
