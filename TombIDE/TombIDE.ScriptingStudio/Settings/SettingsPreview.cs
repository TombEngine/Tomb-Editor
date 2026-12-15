using Nickelony.CodeKit.ColorThemes;
using System;
using System.Collections.Generic;
using System.Windows.Controls;
using System.Windows.Input;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Workbench.Wpf.Options;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The live preview under the settings of a page and beside the themes (plan phase 8): a real editor with a short script for each language, which takes the settings that the
/// window holds the moment a control changes, before anything is applied. It shows the text and how it looks (the font, the colors, the whitespace, the guides) and nothing
/// around the text (no minimap, scroll map or code lenses), and a language with Reindent options shows its script reindented with them.
/// </summary>
internal sealed class SettingsPreview : TabControl, IDisposable
{
	private readonly OptionsViewModel _owner;
	private readonly List<(IScriptLanguage Language, ScriptEditorView View)> _views = [];

	/// <summary>
	/// Initializes a new instance of the <see cref="SettingsPreview"/> class.
	/// </summary>
	/// <param name="previews">Makes the editors.</param>
	/// <param name="languages">The languages to show, one tab for each.</param>
	/// <param name="owner">The model of the window, whose drafts the preview follows.</param>
	/// <param name="theme">The color theme of the editors now.</param>
	public SettingsPreview(EditorPreviewFactory previews, IReadOnlyList<IScriptLanguage> languages, OptionsViewModel owner, ColorTheme? theme)
	{
		_owner = owner;

		// A control that derives from TabControl is not found by the implicit style of TabControl, so it showed the platform look: a white frame around the preview.
		SetResourceReference(StyleProperty, typeof(TabControl));

		foreach (IScriptLanguage language in languages)
		{
			ScriptEditorView view = previews.Create(language, EditorSettings.Create(owner.GetEffectiveValue), theme, PreviewSamples.For(language.Id.Value, owner.GetEffectiveValue));

			// A preview is looked at, not typed in, and an editor takes Tab as a character: with the preview in the tab order the focus never left it, and the settings and the buttons of
			// the window could not be reached by Tab.
			KeyboardNavigation.SetIsTabStop(view, false);
			KeyboardNavigation.SetTabNavigation(view, KeyboardNavigationMode.None);

			_views.Add((language, view));
			Items.Add(new TabItem { Header = language.DisplayName, Content = view });
		}

		owner.DraftChanged += HandleDraftChanged;
	}

	/// <summary>
	/// Gives the previews the code colors of another theme.
	/// </summary>
	/// <param name="theme">The theme, or <see langword="null"/> for the colors of the editor.</param>
	public void ShowTheme(ColorTheme? theme)
	{
		foreach ((_, ScriptEditorView view) in _views)
			view.Theme = theme;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		_owner.DraftChanged -= HandleDraftChanged;

		foreach ((_, ScriptEditorView view) in _views)
			view.Dispose();

		_views.Clear();
	}

	private void HandleDraftChanged(object? sender, EventArgs e)
	{
		ScriptEditorSettings settings = EditorSettings.Create(_owner.GetEffectiveValue);

		foreach ((IScriptLanguage language, ScriptEditorView view) in _views)
		{
			EditorPreviewFactory.Apply(view, settings);
			EditorPreviewFactory.SetText(view, PreviewSamples.For(language.Id.Value, _owner.GetEffectiveValue));
		}
	}
}
