using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Wpf.Editor;
using TombLib.Scripting.Wpf.Theming;
using TombLib.Workbench.Wpf.Options;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The live preview under the settings of a page (plan phase 8): a real editor with a short script for each language, which takes the settings that the window holds the moment a
/// control changes, before anything is applied.
/// </summary>
internal sealed class SettingsPreview : TabControl, IDisposable
{
	private readonly OptionsViewModel _owner;
	private readonly List<ScriptEditorView> _views = [];

	/// <summary>
	/// Initializes a new instance of the <see cref="SettingsPreview"/> class.
	/// </summary>
	/// <param name="previews">Makes the editors.</param>
	/// <param name="languages">The languages to show, one tab for each.</param>
	/// <param name="owner">The model of the window, whose drafts the preview follows.</param>
	/// <param name="theme">The colour theme of the editors now.</param>
	public SettingsPreview(EditorPreviewFactory previews, IReadOnlyList<IScriptLanguage> languages, OptionsViewModel owner, ScriptTheme? theme)
	{
		_owner = owner;

		// A control that derives from TabControl is not found by the implicit style of TabControl, so it showed the platform look: a white frame around the preview.
		SetResourceReference(StyleProperty, typeof(TabControl));

		foreach (IScriptLanguage language in languages)
		{
			ScriptEditorView view = previews.Create(language, EditorSettings.Create(owner.GetEffectiveValue), theme);

			// A preview is looked at, not typed in, and an editor takes Tab as a character: with the preview in the tab order the focus never left it, and the settings and the buttons of
			// the window could not be reached by Tab.
			KeyboardNavigation.SetIsTabStop(view, false);
			KeyboardNavigation.SetTabNavigation(view, KeyboardNavigationMode.None);

			_views.Add(view);
			Items.Add(new TabItem { Header = language.DisplayName, Content = view });
		}

		owner.DraftChanged += HandleDraftChanged;
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		_owner.DraftChanged -= HandleDraftChanged;

		foreach (ScriptEditorView view in _views)
			view.Dispose();

		_views.Clear();
	}

	private void HandleDraftChanged(object? sender, EventArgs e)
	{
		ScriptEditorSettings settings = EditorSettings.Create(_owner.GetEffectiveValue);

		foreach (ScriptEditorView view in _views)
			view.ApplySettings(settings);
	}
}
