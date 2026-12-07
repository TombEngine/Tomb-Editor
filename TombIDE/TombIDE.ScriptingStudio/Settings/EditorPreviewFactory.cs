using Nickelony.CodeKit.ColorThemes;
using Nickelony.CodeKit.Documents;
using Nickelony.CodeKit.Documents.FileSystem;
using Nickelony.CodeKit.Text;
using Nickelony.Toolkit.LocalPaths;
using System;
using System.Collections.Generic;
using System.Linq;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Languages;
using TombLib.Scripting;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// Makes the live previews of the Options window with the real editor host (plan phase 8): a read-only <see cref="ScriptEditorView"/> for each language of the workspace, with a
/// sample text, that takes the settings and the colour theme that the window holds but has not applied.
/// </summary>
internal sealed class EditorPreviewFactory(ScriptWorkspace workspace, LanguageBindingRegistry bindings, DocumentSession documents)
{
	/// <summary>
	/// Gets the languages that the workspace uses, each once, in the order of the profile.
	/// </summary>
	public IReadOnlyList<IScriptLanguage> Languages
		=> [.. bindings.Bindings.Select(static binding => binding.Language).DistinctBy(static language => language.Id)];

	/// <summary>
	/// Makes the preview of a language.
	/// </summary>
	/// <param name="language">The language.</param>
	/// <param name="settings">The settings the preview starts with.</param>
	/// <param name="theme">The theme the preview starts with, or <see langword="null"/> for the colours of the editor.</param>
	/// <returns>The view, which the caller disposes.</returns>
	public ScriptEditorView Create(IScriptLanguage language, ScriptEditorSettings settings, ColorTheme? theme)
	{
		var services = new ScriptEditorServices { IdentityPolicy = documents.IdentityPolicy };
		var view = new ScriptEditorView("preview-" + language.Id.Value, language, workspace.Resources, services, settings);

		var uri = DocumentUri.Untitled("preview-" + language.Id.Value);

		// The sample is opened as the saved text of the view, so that the change markers see an unmodified file.
		var snapshot = new DocumentSnapshot(
			new DocumentKey(Guid.NewGuid()),
			uri,
			"preview",
			Version: 0,
			SavedVersion: 0,
			IsDirty: false,
			new StringTextSnapshot(PreviewSamples.For(language.Id.Value)),
			DocumentFormats.NewText,
			FileStamp.Missing);

		view.DocumentView.OpenAsync(snapshot).AsTask().GetAwaiter().GetResult();
		view.Attach(uri, LanguageFeatures.None, language);
		view.Editor.IsReadOnly = true;
		view.Theme = theme;

		return view;
	}
}
