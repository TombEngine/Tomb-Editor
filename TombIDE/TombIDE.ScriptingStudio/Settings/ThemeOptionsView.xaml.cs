using Nickelony.CodeKit.ColorThemes;
using Nickelony.CodeKit.Editor.Wpf.Themes;
using System;
using System.Collections.Generic;
using System.Windows.Controls;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The page "Theme" of the Options window: the list of the themes, and a live preview of the code colors of the selected one in every language of the workspace.
/// </summary>
internal sealed partial class ThemeOptionsView : UserControl, IDisposable
{
	private readonly ThemePageViewModel _model;
	private readonly List<ScriptEditorView> _previews = [];

	// One tab for each language of the workspace, beside the list of the picker.
	private readonly TabControl _previewTabs = new();

	private IDisposable? _colors;

	/// <summary>
	/// Initializes a new instance of the <see cref="ThemeOptionsView"/> class.
	/// </summary>
	/// <param name="model">The model of the page.</param>
	/// <param name="previews">The previews, one for each language, with their titles.</param>
	public ThemeOptionsView(ThemePageViewModel model, IReadOnlyList<(string Title, ScriptEditorView View)> previews)
	{
		InitializeComponent();

		_model = model;
		DataContext = model;

		foreach ((string title, ScriptEditorView view) in previews)
		{
			_previews.Add(view);
			_previewTabs.Items.Add(new TabItem { Header = title, Content = view });
		}

		Picker.SideContent = _previewTabs;

		ApplyColors();

		model.SelectionChanged += HandleSelectionChanged;
	}

	/// <summary>
	/// Gets the tabs of the previews, one for each language of the workspace.
	/// </summary>
	internal TabControl PreviewTabs => _previewTabs;

	/// <inheritdoc/>
	public void Dispose()
	{
		_model.SelectionChanged -= HandleSelectionChanged;

		_colors?.Dispose();
		_colors = null;

		foreach (ScriptEditorView view in _previews)
			view.Dispose();

		_previews.Clear();
	}

	private void HandleSelectionChanged(object? sender, EventArgs e)
	{
		ApplyColors();

		ColorTheme? theme = _model.PreviewTheme;

		foreach (ScriptEditorView view in _previews)
			view.Theme = theme;
	}

	// The view of a theme sets the colours of the text (Theme), and the colours of the editor itself (background, selection, margins) come from the resources: the application's
	// hold the theme that is applied, so the previews read the colours of the chosen theme from the resources of their own tab control, which the editors below it find first.
	private void ApplyColors()
	{
		_colors?.Dispose();
		_colors = _model.PreviewColors is { } colors ? EditorThemeColorApplier.Apply(_previewTabs.Resources, colors) : null;
	}
}
