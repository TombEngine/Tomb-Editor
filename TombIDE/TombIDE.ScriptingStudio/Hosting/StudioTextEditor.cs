using ICSharpCode.AvalonEdit;
using Nickelony.CodeKit.Editor.Wpf.Themes;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Settings;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// The plain text editor that the studio gives its host (<see cref="IStudioTextEditor"/>): the text editor of the code editors with the style of the editor theme, no line numbers, and the font, the
/// size and the word wrap of the studio's editor settings, which it follows while it lives.
/// </summary>
internal sealed class StudioTextEditor : IStudioTextEditor
{
	private readonly TextEditor _editor;
	private readonly EditorSettingsService _settings;

	private bool _isSettingText;

	/// <summary>
	/// Initializes a new instance of the <see cref="StudioTextEditor"/> class.
	/// </summary>
	/// <param name="settings">The settings of the editors of the studio.</param>
	public StudioTextEditor(EditorSettingsService settings)
	{
		_settings = settings;

		_editor = new TextEditor
		{
			ShowLineNumbers = false,
			BorderThickness = new Thickness(0),
			Padding = new Thickness(8, 4, 8, 4),
			HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto
		};

		EditorSurface.ApplyStyle(_editor);
		ApplySettings();

		_editor.TextChanged += HandleTextChanged;
		_settings.Changed += HandleSettingsChanged;
	}

	/// <inheritdoc/>
	public event EventHandler? TextChanged;

	/// <inheritdoc/>
	public FrameworkElement View => _editor;

	/// <inheritdoc/>
	public string Text
	{
		get => _editor.Text;
		set
		{
			if (string.Equals(_editor.Text, value, StringComparison.Ordinal))
				return;

			_isSettingText = true;

			try
			{
				_editor.Text = value;
			}
			finally
			{
				_isSettingText = false;
			}

			TextChanged?.Invoke(this, EventArgs.Empty);
		}
	}

	/// <inheritdoc/>
	public void Dispose()
	{
		_editor.TextChanged -= HandleTextChanged;
		_settings.Changed -= HandleSettingsChanged;
	}

	private void ApplySettings()
	{
		_editor.FontFamily = new FontFamily(_settings.Current.FontFamily);
		_editor.FontSize = _settings.Current.FontSize;
		_editor.WordWrap = _settings.Current.WordWrap;
	}

	private void HandleSettingsChanged(object? sender, EventArgs e)
		=> ApplySettings();

	private void HandleTextChanged(object? sender, EventArgs e)
	{
		if (!_isSettingText)
			TextChanged?.Invoke(this, EventArgs.Empty);
	}
}
