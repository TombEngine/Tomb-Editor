using System;
using System.Collections.Generic;
using System.Windows.Controls;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Settings;

/// <summary>
/// The page of colour themes of the Options window: the list of the themes, and a live preview of the chosen one in every language of the workspace.
/// </summary>
internal sealed partial class ThemeOptionsView : UserControl, IDisposable
{
	private readonly ThemePageViewModel _model;
	private readonly List<ScriptEditorView> _previews = [];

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
			Previews.Items.Add(new TabItem { Header = title, Content = view });
		}

		model.SelectionChanged += HandleSelectionChanged;
		Unloaded += (_, _) => Dispose();
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		_model.SelectionChanged -= HandleSelectionChanged;

		foreach (ScriptEditorView view in _previews)
			view.Dispose();

		_previews.Clear();
	}

	private void HandleSelectionChanged(object? sender, EventArgs e)
	{
		foreach (ScriptEditorView view in _previews)
			view.Theme = _model.PreviewTheme?.Theme;
	}
}
