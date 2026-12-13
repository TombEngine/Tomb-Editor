using Nickelony.CodeKit.ColorThemes;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Documents.Views;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Languages;
using TombLib.Scripting;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// Makes the live previews of the Options window with the real editor host (plan phase 8): a read-only <see cref="ScriptEditorView"/> for each language of the workspace, with a
/// sample text, that takes the settings and the color theme that the window holds but has not applied.
/// </summary>
internal sealed class EditorPreviewFactory(ScriptWorkspace workspace, LanguageBindingRegistry bindings, DocumentSession documents)
{
	// The version of the last snapshot that a preview was given: a view ignores a snapshot that is not newer than the one it holds.
	private static long s_version;

	private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

	/// <summary>
	/// Gets the languages that the workspace uses, each once, in the order of the profile.
	/// </summary>
	public IReadOnlyList<IScriptLanguage> Languages
		=> [.. bindings.Bindings.Select(static binding => binding.Language).DistinctBy(static language => language.Id)];

	/// <summary>
	/// Gives the settings of an editor to a preview: what the settings say about the text (the font, the whitespace, the guides, the brackets, the underlined errors), without what
	/// is not part of the text. A preview shows no minimap, scroll map, code lenses, inlay hints, breadcrumbs or sticky scroll, whatever the settings say; this one place decides it
	/// for the first settings of a preview and for every change of them, so a change of the minimap setting while the window is open cannot bring the minimap back.
	/// </summary>
	/// <param name="settings">The settings that the window holds.</param>
	/// <returns>The settings of the preview.</returns>
	public static ScriptEditorSettings ForPreview(ScriptEditorSettings settings)
		=> settings with
		{
			OverviewRuler = false,
			Minimap = false,
			CodeLenses = false,
			InlayHints = false,
			InlineCompletions = false,
			InlineValues = false,
			LinkedEditing = false,
			DocumentColors = false,
			Breadcrumbs = false,
			StickyScroll = false,
			WordHighlight = false,
			AutocompleteEnabled = false,
			WheelZoom = false
		};

	/// <summary>
	/// Gives new settings to a preview.
	/// </summary>
	/// <param name="view">The preview.</param>
	/// <param name="settings">The settings that the window holds; <see cref="ForPreview"/> takes out what a preview does not show.</param>
	public static void Apply(ScriptEditorView view, ScriptEditorSettings settings)
	{
		view.ApplySettings(ForPreview(settings));

		// The scroll map hides the scroll bar of the editor and gives it back when it goes: a preview has neither.
		HideScrollBars(view);
	}

	/// <summary>
	/// Shows another text in a preview, as the saved text of its document, so the change markers still see an unmodified file. A preview that does not take the text at once
	/// keeps the text it shows, and the reason is logged: this runs from setting changes, where a throw would leave the Options window.
	/// </summary>
	/// <param name="view">The preview.</param>
	/// <param name="text">The text to show.</param>
	public static void SetText(ScriptEditorView view, string text)
	{
		if (view.DocumentView.DocumentKey is not { } key || view.DocumentUri is not { } uri || string.Equals(view.Editor.Document.Text, text, StringComparison.Ordinal))
			return;

		DocumentSnapshot snapshot = CreateSnapshot(key, uri, text);
		ValueTask<DocumentViewRefreshResult> refreshing = view.DocumentView.RefreshAsync(snapshot);

		if (!refreshing.IsCompletedSuccessfully || refreshing.Result.Outcome != DocumentViewRefreshOutcome.Refreshed)
		{
			s_logger.Warn("The preview of {0} did not take its new text at once, so it keeps the text it shows.", uri);

			return;
		}

		// The words of the new text get their colors from the features of the preview, which are given the text as an editor gives it to its features.
		view.Features?.DocumentSynchronization?.UpdateDocument(uri, text, snapshot.Version);
	}

	/// <summary>
	/// Makes the preview of a language.
	/// </summary>
	/// <param name="language">The language.</param>
	/// <param name="settings">The settings the preview starts with.</param>
	/// <param name="theme">The theme the preview starts with, or <see langword="null"/> for the colors of the editor.</param>
	/// <param name="text">The text the preview starts with, or <see langword="null"/> for the sample of the language.</param>
	/// <returns>The view, which the caller disposes.</returns>
	public ScriptEditorView Create(IScriptLanguage language, ScriptEditorSettings settings, ColorTheme? theme, string? text = null)
	{
		var services = new ScriptEditorServices { IdentityPolicy = documents.IdentityPolicy };
		var view = new ScriptEditorView("preview-" + language.Id.Value, language, workspace.Resources, services, ForPreview(settings));

		LanguageFeatures features = CreatePreviewFeatures(language, out string? folder);

		// A language that colors its words through its features needs a file path to name the document by. The sample is never written to it; the features of IrisScript still
		// read the project around it (Script.txt and its includes, the language files, the TRNG environment) on a pool thread.
		DocumentUri uri = features.DocumentSynchronization is not null && folder is not null
			? DocumentUri.FromLocalPath(Path.Combine(folder, "options-preview-" + language.Id.Value + ".txt"))
			: DocumentUri.Untitled("preview-" + language.Id.Value);

		// The sample is opened as the saved text of the view, so that the change markers see an unmodified file.
		DocumentSnapshot snapshot = CreateSnapshot(new DocumentKey(Guid.NewGuid()), uri, text ?? PreviewSamples.For(language.Id.Value));

		// Opening a snapshot that is already in memory completes at once; the factory is synchronous and runs on the UI thread, so it never
		// blocks on a pending open, which could wait for this very thread.
		ValueTask<DocumentViewOpenResult> opening = view.DocumentView.OpenAsync(snapshot);

		if (!opening.IsCompletedSuccessfully || opening.Result.Outcome != DocumentViewOpenOutcome.Opened)
			throw new InvalidOperationException("The preview document did not open at once as a new file; the preview factory cannot wait for it on the UI thread.");

		view.Attach(uri, features, language);
		features.DocumentSynchronization?.OpenDocument(uri, snapshot.Content, snapshot.Version);

		view.Editor.IsReadOnly = true;
		view.Theme = theme;

		HideScrollBars(view);

		return view;
	}

	// The features that color the sample of a language: what the language tells about a text on its own, as the binding of the workspace sees it.
	private LanguageFeatures CreatePreviewFeatures(IScriptLanguage language, out string? folder)
	{
		ActiveBinding? binding = bindings.Bindings.FirstOrDefault(candidate => candidate.Language.Id == language.Id);

		folder = binding?.Root;

		return binding is null ? LanguageFeatures.None : language.CreatePreviewFeatures(binding.Context);
	}

	private static DocumentSnapshot CreateSnapshot(DocumentKey key, DocumentUri uri, string text)
	{
		long version = Interlocked.Increment(ref s_version);

		return new DocumentSnapshot(
			key,
			uri,
			"preview",
			Version: version,
			SavedVersion: version,
			IsDirty: false,
			new StringTextSnapshot(text),
			DocumentFormats.NewText,
			FileStamp.Missing);
	}

	private static void HideScrollBars(ScriptEditorView view)
	{
		view.Editor.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
		view.Editor.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
	}
}
