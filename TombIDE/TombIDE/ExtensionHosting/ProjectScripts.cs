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
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Threading;

namespace TombIDE.ExtensionHosting;

/// <summary>
/// Gives the script files of the open projects to the extensions.
/// </summary>
internal sealed class ProjectScripts : IProjectScripts
{
	private readonly ShellViewModel _shell;
	private readonly OpenStudios _studios;
	private readonly ProjectOpening _opening;
	private readonly ExtensionNotices _notices;
	private readonly Localizer _text;
	private readonly IUiDispatcher? _dispatcher;
	private readonly NoticeQueue<Happening> _queue;

	/// <summary>
	/// Initializes a new instance of the <see cref="ProjectScripts"/> class.
	/// </summary>
	/// <param name="shell">Holds the open projects.</param>
	/// <param name="studios">Finds the script editors.</param>
	/// <param name="opening">Knows what a project is in the middle of.</param>
	/// <param name="notices">Tells the extensions what changed.</param>
	/// <param name="text">The texts.</param>
	/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
	public ProjectScripts(ShellViewModel shell, OpenStudios studios, ProjectOpening opening, ExtensionNotices notices, Localizer text, IUiDispatcher? dispatcher = null)
	{
		_shell = shell;
		_studios = studios;
		_opening = opening;
		_notices = notices;
		_text = text;
		_dispatcher = dispatcher;
		_queue = new NoticeQueue<Happening>(dispatcher, Raise, notices);

		studios.Follow(Attach);
	}

	/// <inheritdoc/>
	public event Func<ScriptFileNotice, Task>? Changed;

	/// <inheritdoc/>
	public event Func<ScriptFileNotice, Task>? Saved;

	/// <inheritdoc/>
	public event Func<ScriptEditorNotice, Task>? OpenFilesChanged;

	/// <inheritdoc/>
	public event Func<ScriptEditorNotice, Task>? ActiveChanged;

	private enum HappeningKind
	{
		OpenFiles,
		Active,
		Changed,
		Saved
	}

	/// <inheritdoc/>
	public Task<IReadOnlyList<ScriptFile>?> GetFilesAsync(ProjectId project, CancellationToken cancellationToken = default)
		=> _dispatcher.RunAsync<IReadOnlyList<ScriptFile>?>(
			async () => await FindScriptsAsync(project, cancellationToken).ConfigureAwait(true) is { } scripts
				? [.. (await scripts.GetFilesAsync(cancellationToken).ConfigureAwait(true)).Select(file => ScriptCopies.Copy(project, file))]
				: null,
			cancellationToken);

	/// <inheritdoc/>
	public Task<ScriptText?> ReadAsync(ProjectId project, string fileName, CancellationToken cancellationToken = default)
		=> _dispatcher.RunAsync(
			async () => await FindScriptsAsync(project, cancellationToken).ConfigureAwait(true) is { } scripts && await scripts.ReadAsync(fileName, cancellationToken).ConfigureAwait(true) is { } text
				? new ScriptText(ScriptCopies.Copy(project, text.File), text.Text, text.Revision)
				: null,
			cancellationToken);

	/// <inheritdoc/>
	public ActiveScript? GetActive(ProjectId project)
	{
		StudioActiveScript? active = null;

		_dispatcher.RunOnUiThread(() => active = _studios.FindStarted(project)?.Scripts.GetActive());

		return active is null ? null : new ActiveScript(ScriptCopies.Copy(project, active.File), active.Selection is { } selection ? ScriptCopies.ToTextRange(selection) : null);
	}

	/// <inheritdoc/>
	public Task<ProjectOutcome> ShowAsync(ProjectId project, string fileName, TextRange? range = null, CancellationToken cancellationToken = default)
	{
		Nickelony.CodeKit.Text.TextPositionRange? place = range is { } part ? ScriptCopies.ToStudioRange(part) : null;

		return _dispatcher.RunAsync(() => ShowOnUiThreadAsync(project, fileName, (scripts, path) => scripts.ShowAsync(path, place, cancellationToken), cancellationToken), cancellationToken);
	}

	/// <inheritdoc/>
	public Task<ProjectOutcome> ShowLineAsync(ProjectId project, string fileName, int line, CancellationToken cancellationToken = default)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(line, 1);

		return _dispatcher.RunAsync(() => ShowOnUiThreadAsync(project, fileName, (scripts, path) => scripts.ShowLineAsync(path, line - 1, cancellationToken), cancellationToken), cancellationToken);
	}

	private async Task<ProjectOutcome> ShowOnUiThreadAsync(ProjectId project, string fileName, Func<IStudioScripts, string, Task<bool>> show, CancellationToken cancellationToken)
	{
		if (_shell.Find(project) is not { } session)
			return ProjectOpening.Refuse(RefusalKind.NothingOpen, _text["TombIDE.Shell.Extensions.NotOpen"]);

		if (await _studios.StartAsync(session, cancellationToken).ConfigureAwait(true) is not { Scripts: { } scripts })
			return ProjectOpening.Refuse(RefusalKind.NothingOpen, _text.Format("TombIDE.Shell.Extensions.NoScriptEditor", session.Name));

		if (scripts.Find(fileName) is not { } file)
			return ProjectOpening.Refuse(RefusalKind.NotPossible, _text.Format("TombIDE.Shell.Extensions.Edit.NoScript", fileName), session);

		if ((_opening.GetWindowReason() ?? _opening.GetOperationReason(session)) is { } reason)
			return ProjectOpening.Refuse(RefusalKind.Busy, reason, session);

		if (_shell.ActiveSession is null && !_shell.StartPage.CanLeave)
			return ProjectOpening.Refuse(RefusalKind.Busy, _text["TombIDE.Shell.Extensions.PageWorks"], session);

		// The place scrolls into view only in an editor that is seen.
		_shell.SwitchTo(session);
		session.ShowScriptPage();

		return await show(scripts, file.Path).ConfigureAwait(true)
			? new ProjectOutcome(OutcomeKind.Done) { Project = ProjectCopies.Copy(session.Session) }
			: ProjectOpening.Refuse(RefusalKind.Failed, _text.Format("TombIDE.Shell.Extensions.Edit.Unreadable", Path.GetFileName(file.Path)), session);
	}

	private async Task<IStudioScripts?> FindScriptsAsync(ProjectId project, CancellationToken cancellationToken)
		=> _shell.Find(project) is { } session && await _studios.StartAsync(session, cancellationToken).ConfigureAwait(true) is { } studio ? studio.Scripts : null;

	private void Attach(ProjectId project, IStudioAccess studio)
	{
		IStudioScripts scripts = studio.Scripts;

		scripts.Changed += (_, e) => AddFile(HappeningKind.Changed, e);
		scripts.Saved += (_, e) => AddFile(HappeningKind.Saved, e);
		scripts.OpenFilesChanged += (_, _) => _queue.Add(new Happening(project, HappeningKind.OpenFiles, string.Empty));
		scripts.ActiveChanged += (_, _) => _queue.Add(new Happening(project, HappeningKind.Active, string.Empty));

		void AddFile(HappeningKind kind, StudioScriptEventArgs e)
		{
			var happening = new Happening(project, kind, e.Path);

			// The script editor knows which extension wrote a file, also when the change comes a moment after the edit.
			if (e.Origin is string extension)
				_ = _notices.ChangeAs(extension, () => Add(happening));
			else
				_ = Add(happening);
		}

		bool Add(Happening happening)
		{
			_queue.Add(happening);

			return true;
		}
	}

	private void Raise(Happening happening, string? author)
	{
		// The tabs of a project that is closed go one by one, which says nothing.
		if (_shell.Find(happening.Project) is not { IsClosing: false })
			return;

		if (happening.Kind is HappeningKind.OpenFiles or HappeningKind.Active)
			_notices.Raise(happening.Kind == HappeningKind.Active ? ActiveChanged : OpenFilesChanged, new ScriptEditorNotice(happening.Project));
		else
			_ = _notices.RaiseAsync(happening.Kind == HappeningKind.Saved ? Saved : Changed, extension => new ScriptFileNotice(happening.Project, happening.Path) { IsOwn = author is not null && author == extension });
	}

	private readonly record struct Happening(ProjectId Project, HappeningKind Kind, string Path) : IComparable<Happening>
	{
		public int CompareTo(Happening other)
		{
			int order = (Project.Value, Kind).CompareTo((other.Project.Value, other.Kind));

			return order != 0 ? order : string.Compare(Path, other.Path, StringComparison.OrdinalIgnoreCase);
		}
	}
}
