using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.CodeKit.Text;
using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using TombIDE.ScriptingStudio.Documents;
using TombIDE.ScriptingStudio.Navigation;
using TombIDE.ScriptingStudio.Settings;

namespace TombIDE.ScriptingStudio.Features.Output;

/// <summary>
/// The view model of the Compiler Output pane: the lines, clear and copy, word wrap, the scroll lock, the font of the editors, and the jump to a file link.
/// </summary>
internal sealed partial class OutputViewModel : ObservableObject, IDisposable
{
	private readonly OutputService _output;
	private readonly INavigationService _navigation;
	private readonly EditorSettingsService _editor;
	private readonly IFileShell _shell;

	[ObservableProperty]
	private bool _wordWrap;

	[ObservableProperty]
	private bool _autoScroll = true;

	[ObservableProperty]
	private FontFamily _fontFamily;

	[ObservableProperty]
	private double _fontSize;

	/// <summary>
	/// Initializes a new instance of the <see cref="OutputViewModel"/> class.
	/// </summary>
	/// <param name="output">The lines of the output.</param>
	/// <param name="navigation">The navigation service, which a link goes through.</param>
	/// <param name="editor">The settings of the editors, whose font the output takes.</param>
	/// <param name="shell">The shell, which shows a file that is no text in its folder.</param>
	public OutputViewModel(OutputService output, INavigationService navigation, EditorSettingsService editor, IFileShell shell)
	{
		_output = output;
		_navigation = navigation;
		_editor = editor;
		_shell = shell;

		_fontFamily = new FontFamily(editor.Current.FontFamily);
		_fontSize = editor.Current.FontSize;

		editor.Changed += HandleEditorChanged;
	}

	/// <summary>
	/// Gets the lines of the output.
	/// </summary>
	public OutputService Output => _output;

	/// <inheritdoc/>
	public void Dispose()
		=> _editor.Changed -= HandleEditorChanged;

	/// <summary>
	/// Goes to the place that a line names, or shows the file that it names in its folder when that file is no text.
	/// </summary>
	/// <param name="line">The line.</param>
	/// <returns>A task that completes when the place is shown.</returns>
	[RelayCommand]
	public async Task OpenAsync(OutputLine? line)
	{
		if (line is { RevealPath: { } revealPath })
		{
			_shell.OpenContainingFolder(revealPath);

			return;
		}

		if (line?.Target is not { } target)
			return;

		TextPositionRange? range = target.Position is { } position ? new TextPositionRange(position, position) : null;

		_ = await _navigation.GoToAsync(new NavigationTarget(target.DocumentUri, range)).ConfigureAwait(true);
	}

	[RelayCommand]
	private void Clear()
		=> _output.Clear();

	[RelayCommand]
	private void CopyAll()
	{
		if (_output.Lines.Count > 0)
			Clipboard.SetText(_output.GetText());
	}

	// The output is drawn in the font of the code editors, live.
	private void HandleEditorChanged(object? sender, EventArgs e)
	{
		FontFamily = new FontFamily(_editor.Current.FontFamily);
		FontSize = _editor.Current.FontSize;
	}
}
