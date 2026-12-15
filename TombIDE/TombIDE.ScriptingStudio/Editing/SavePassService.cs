using Microsoft.Extensions.Logging;
using Nickelony.CodeKit.Editor.Formatting;
using Nickelony.Toolkit.EditorConfig;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Hosting;
using TombIDE.ScriptingStudio.Settings;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Settings;

namespace TombIDE.ScriptingStudio.Editing;

/// <summary>
/// The pass over the text that a save of the user makes (owner feedback 2): trim the trailing whitespace of the lines, and end the file with a newline, each only when it is asked
/// for.
/// </summary>
/// <remarks>
/// <para>
/// What a file asks for is the <c>.editorconfig</c> of the file where it sets <c>trim_trailing_whitespace</c> or <c>insert_final_newline</c>, and the settings
/// <see cref="EditorSettings.TrimTrailingWhitespaceOnSave"/> and <see cref="EditorSettings.InsertFinalNewlineOnSave"/> otherwise; both are off by default, as in VS Code. The
/// line endings of a file are never changed by a save (the <c>end_of_line</c> of an <c>.editorconfig</c> is not applied): the endings change only when the user chooses
/// one from the status bar.
/// </para>
/// <para>
/// The pass edits one editor of the document, the active one when it shows the document and the first otherwise (the other editors follow the store), in one undo step before
/// the text is published and written, so the file on disk and the text in the editor agree and Undo takes the pass back. It runs for a save of the user (Save, Save All, a save
/// from a prompt, Save with Encoding, Save As), not for an autosave or an automation, and never for a read-only editor. Save As reads the <c>.editorconfig</c> of the new place of the
/// file.
/// </para>
/// <para>
/// The trim spares the line of the caret of every editor of the document, so a user who is typing at the end of a line, in whichever of the editors, does not lose the space
/// just typed, and the lines inside a multi-line string of the language (a Lua long string), whose whitespace is the text of the string. The library pass takes both as options
/// (<c>SavePassOptions.ExtraCaretLineNumbers</c> and <c>LiteralLineNumbers</c>), which <c>ScriptEditingBehaviors.ApplySavePass</c> fills.
/// </para>
/// </remarks>
internal sealed class SavePassService : IStudioStartupStep, IDisposable
{
	private readonly DocumentSession _documents;
	private readonly ISettings _settings;
	private readonly ILogger<SavePassService> _logger;

	private bool _isDisposed;

	/// <summary>
	/// Initializes a new instance of the <see cref="SavePassService"/> class.
	/// </summary>
	/// <param name="documents">The documents whose saves the pass belongs to.</param>
	/// <param name="settings">The settings that say what the pass changes when no <c>.editorconfig</c> does.</param>
	/// <param name="logger">The logger.</param>
	public SavePassService(DocumentSession documents, ISettings settings, ILogger<SavePassService> logger)
	{
		_documents = documents;
		_settings = settings;
		_logger = logger;
	}

	/// <inheritdoc/>
	public StudioStage Stage => StudioStage.Commands;

	/// <inheritdoc/>
	public Task StartAsync(CancellationToken cancellationToken)
	{
		_documents.Saving += HandleSaving;

		return Task.CompletedTask;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		if (_isDisposed)
			return;

		_isDisposed = true;

		_documents.Saving -= HandleSaving;
	}

	/// <summary>
	/// Works out what the pass changes for a file.
	/// </summary>
	/// <param name="filePath">The path of the file, or <see langword="null"/> for a document with no file.</param>
	/// <returns>The options of the pass.</returns>
	public SavePassOptions CreateOptions(string? filePath)
	{
		EditorConfigSettings configured = ReadConfiguration(filePath);

		return new SavePassOptions
		{
			TrimTrailingWhitespace = configured.TrimTrailingWhitespace ?? _settings.Get(EditorSettings.TrimTrailingWhitespaceOnSave),
			InsertFinalNewline = configured.InsertFinalNewline ?? _settings.Get(EditorSettings.InsertFinalNewlineOnSave)
		};
	}

	private EditorConfigSettings ReadConfiguration(string? filePath)
	{
		if (filePath is null)
			return EditorConfigSettings.Empty;

		try
		{
			return EditorConfigReader.Read(filePath);
		}
		catch (ArgumentException exception)
		{
			_logger.LogWarning(exception, "The .editorconfig of {Path} could not be read.", filePath);

			return EditorConfigSettings.Empty;
		}
	}

	private void HandleSaving(object? sender, DocumentSavingEventArgs e)
	{
		// The pass edits the editor the user types in: the active one when it shows the document, otherwise the first. The other editors follow the store.
		List<ScriptEditorView> views = [.. _documents.Views.Where(candidate => candidate.DocumentUri is { } uri && _documents.IdentityPolicy.Comparer.Equals(uri, e.DocumentUri))];
		ScriptEditorView? view = _documents.ActiveView is { } active && views.Contains(active) ? active : views.FirstOrDefault();

		// A read-only editor, such as a library stub, is never changed by a save.
		if (view is null or { Editor.IsReadOnly: true })
			return;

		// The .editorconfig of the file that the save writes: for a Save As, the new place of the file.
		SavePassOptions options = CreateOptions(e.FilePath);

		if (options is { TrimTrailingWhitespace: false, InsertFinalNewline: false })
			return;

		// The line of the caret of every other editor of the document keeps its trailing whitespace too: the user may be typing there.
		int[] otherCarets = [.. views.Where(other => !ReferenceEquals(other, view)).Select(static other => other.Editor.CaretOffset)];

		_ = view.ApplySavePass(options, otherCarets);
	}
}
