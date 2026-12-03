using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Settings;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// The indentation of a document as the user sets it (owner feedback 2): every editor of one document shows one indentation, so a choice made in one tab (the status
/// bar item, a command) reaches the other editors of the file, and an editor that opens beside another one takes what the first one shows.
/// </summary>
/// <remarks>
/// The seed of a new document (the <c>.editorconfig</c>, the text, the settings) belongs to <see cref="ScriptEditorView.Indentation"/>; this service only keeps the
/// editors of a document in step. A conversion edits the text once, and the store carries the edit to the other editors. It is a startup step of its own, so the editors that open
/// (or come back with a restored session) follow each other whether or not the status bar or a command has asked for the service yet.
/// </remarks>
internal sealed class IndentationService : IStudioStartupStep, IDisposable
{
	private readonly DocumentSession _documents;
	private readonly EditorSettingsService _settings;

	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="IndentationService"/> class.
	/// </summary>
	/// <param name="documents">The documents whose editors are kept in step.</param>
	/// <param name="settings">The settings that give the defaults of a detection.</param>
	public IndentationService(DocumentSession documents, EditorSettingsService settings)
	{
		_documents = documents;
		_settings = settings;
	}

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Services;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		// The editors that open from now on take the indentation of the editor that shows the file already, whatever else is on the screen.
		_documents.ViewOpened += HandleViewOpened;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_documents.ViewOpened -= HandleViewOpened;
	}

	/// <summary>
	/// Makes the editors of the document of a view indent as given, and leaves the text alone.
	/// </summary>
	/// <param name="view">The editor the choice was made in.</param>
	/// <param name="insertSpaces"><see langword="true"/> for spaces, <see langword="false"/> for a tab character.</param>
	/// <param name="size">The columns of one level.</param>
	public void Use(ScriptEditorView view, bool insertSpaces, int size)
	{
		view.Indentation.Use(insertSpaces, size);

		Share(view);
	}

	/// <summary>
	/// Reads the indentation from the text of the document of a view, with the defaults of the settings for what the text does not show.
	/// </summary>
	/// <param name="view">The editor whose text is read.</param>
	public void Detect(ScriptEditorView view)
	{
		_ = view.Indentation.Detect(_settings.Current.InsertSpaces, _settings.Current.TabSize);

		Share(view);
	}

	/// <summary>
	/// Converts the leading tabs of the document to spaces, in one undo step.
	/// </summary>
	/// <param name="view">The editor whose text is converted.</param>
	/// <returns><see langword="true"/> when a line changed.</returns>
	public bool ConvertToSpaces(ScriptEditorView view)
	{
		bool changed = view.Indentation.ConvertToSpaces();

		Share(view);

		return changed;
	}

	/// <summary>
	/// Converts the leading spaces of the document to tabs, in one undo step.
	/// </summary>
	/// <param name="view">The editor whose text is converted.</param>
	/// <returns><see langword="true"/> when a line changed.</returns>
	public bool ConvertToTabs(ScriptEditorView view)
	{
		bool changed = view.Indentation.ConvertToTabs();

		Share(view);

		return changed;
	}

	private void HandleViewOpened(object? sender, DocumentViewEventArgs e)
	{
		if (e.View.DocumentUri is not { } documentUri)
			return;

		ScriptEditorView? other = OtherViewsOf(e.View, documentUri).FirstOrDefault();

		if (other is not null)
			e.View.Indentation.Follow(other.Indentation);
	}

	private void Share(ScriptEditorView view)
	{
		if (view.DocumentUri is not { } documentUri)
			return;

		foreach (ScriptEditorView other in OtherViewsOf(view, documentUri))
			other.Indentation.Follow(view.Indentation);
	}

	private IEnumerable<ScriptEditorView> OtherViewsOf(ScriptEditorView view, DocumentUri documentUri)
		=> _documents.Views.Where(other => !ReferenceEquals(other, view) && other.DocumentUri is { } uri && _documents.IdentityPolicy.Comparer.Equals(uri, documentUri));
}
