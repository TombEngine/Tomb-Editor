using NLog;
using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using TombIDE.Presentation.Shell;
using TombIDE.Presentation.Shell.Notices;
using TombLib.AgentNotes;

namespace TombIDE.Presentation.Game;

/// <summary>
/// The Notes for AI agents section of the Game page: what the user tells an agent about the whole project, in a file beside the project file. The text is written a moment after the last change,
/// as the settings of the splash screen are, and before the game starts, the page is left or the project closes.
/// </summary>
/// <remarks>
/// A file that something else changed while the user was writing is not replaced: the box offers the choice, and whoever cannot wait for it (<see cref="FlushAsync"/>) asks.
/// </remarks>
public sealed class AgentNotesSectionViewModel : GameSectionViewModel
{
	/// <summary>How long the text must be still before it is written.</summary>
	public static readonly TimeSpan SaveDelay = TimeSpan.FromSeconds(1);

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	private readonly ProjectSessionViewModel _session;
	private readonly GameServices _services;
	private IDisposable? _pendingSave;
	private Task? _question;
	private NoticeViewModel? _notice;

	/// <summary>
	/// Creates the section.
	/// </summary>
	/// <param name="session">The project that the section is about.</param>
	/// <param name="services">What the page needs from the application.</param>
	public AgentNotesSectionViewModel(ProjectSessionViewModel session, GameServices services)
		: base(GameSectionIds.Notes, services.Text, "TombIDE.Shell.Game.Notes.")
	{
		_session = session;
		_services = services;

		Document = new AgentNotesDocument(AgentNotesOwner.Project, session.ProjectFile);
		Document.PropertyChanged += OnDocumentPropertyChanged;
	}

	/// <summary>Gets the notes as the user edits them.</summary>
	public AgentNotesDocument Document { get; }

	/// <summary>Gets a value indicating whether the text has changes that are not in the file.</summary>
	public bool HasPendingSave => Document.HasChanges;

	/// <summary>Gets why the notes were not saved, or <see langword="null"/>.</summary>
	public NoticeViewModel? Notice
	{
		get => _notice;
		private set => SetProperty(ref _notice, value);
	}

	/// <summary>
	/// Reads the file again, beside the project file as it is now.
	/// </summary>
	public void Refresh()
	{
		Document.MoveTo(_session.ProjectFile);
		Document.Refresh();
	}

	/// <summary>
	/// Writes the text that waits to be written, now. When something else changed the file, the user is asked which text stays.
	/// </summary>
	/// <returns>A task that is complete when the text is written or dropped.</returns>
	public async Task FlushAsync()
	{
		if (Save())
			return;

		// The end of the project can come while the page that was left asks: that is one question.
		_question ??= AskAsync();

		try
		{
			await _question;
		}
		finally
		{
			_question = null;
		}
	}

	private async Task AskAsync()
	{
		bool replace = await _services.Prompts.ConfirmAsync(
			Title,
			_services.Text.Format("TombIDE.Shell.Game.Notes.OutsideChange", _session.Name),
			_services.Text["TombIDE.Shell.Game.Notes.Replace"],
			_services.Text["TombIDE.Shell.Game.Notes.Drop"]);

		// The user can have answered in the box meanwhile.
		if (!Document.HasOutsideChange)
			return;

		if (replace)
			Document.KeepText();
		else
			Document.LoadFile();

		_ = Save();
	}

	private void OnDocumentPropertyChanged(object? sender, PropertyChangedEventArgs e)
	{
		_pendingSave?.Dispose();
		_pendingSave = null;

		// The box asks about an outside change, and the choice of the user comes back here as a change.
		if (Document.HasChanges && !Document.HasOutsideChange)
			_pendingSave = _services.Dispatcher.Schedule(SaveDelay, () => _ = Save());
	}

	// False when the user has to choose between two texts first. A write that failed is not tried again before the next change of the text; the notice says so.
	private bool Save()
	{
		_pendingSave?.Dispose();
		_pendingSave = null;

		if (!Document.HasChanges)
			return true;

		try
		{
			if (!Document.Save())
				return false;

			Notice = null;
			_services.Status.Report(_services.Text["TombIDE.Shell.Game.Notes.Saved"]);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			s_logger.Warn(exception, "The notes for AI agents of {0} could not be written.", _session.Name);

			Notice = new NoticeViewModel(NoticeSeverity.Error, _services.Text["TombIDE.Shell.Game.Notes.SaveFailed"]) { AutomationId = "NotesNotice" };
		}

		return true;
	}
}
