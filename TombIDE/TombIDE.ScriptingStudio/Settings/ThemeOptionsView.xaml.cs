using Nickelony.CodeKit.Editor.Wpf.Themes;
using System;
using System.Windows.Controls;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The page "Theme" of the Options window: the list of the themes, and a live preview of the code colors of the selected one in every language of the workspace.
/// </summary>
internal sealed partial class ThemeOptionsView : UserControl, IDisposable
{
	private readonly ThemePageViewModel _model;
	private readonly SettingsPreview _previewTabs;

	private IDisposable? _colors;

	/// <summary>
	/// Initializes a new instance of the <see cref="ThemeOptionsView"/> class.
	/// </summary>
	/// <param name="model">The model of the page.</param>
	/// <param name="previews">The previews, one tab for each language of the workspace, which follow the settings of the window too.</param>
	public ThemeOptionsView(ThemePageViewModel model, SettingsPreview previews)
	{
		InitializeComponent();

		_model = model;
		_previewTabs = previews;
		DataContext = model;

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

		_previewTabs.Dispose();
	}

	private void HandleSelectionChanged(object? sender, EventArgs e)
	{
		ApplyColors();

		_previewTabs.ShowTheme(_model.PreviewTheme);
	}

	// The view of a theme sets the colors of the text (Theme), and the colors of the editor itself (background, selection, margins) come from the resources: the application's
	// hold the theme that is applied, so the previews read the colors of the chosen theme from the resources of their own tab control, which the editors below it find first.
	private void ApplyColors()
	{
		_colors?.Dispose();
		_colors = _model.PreviewColors is { } colors ? EditorThemeColorApplier.Apply(_previewTabs.Resources, colors) : null;
	}
}
