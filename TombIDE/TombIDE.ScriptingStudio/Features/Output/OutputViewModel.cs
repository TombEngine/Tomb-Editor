using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nickelony.CodeKit.Text;
using System;
using System.Threading.Tasks;
using System.Windows;
using TombIDE.ScriptingStudio.Navigation;

namespace TombIDE.ScriptingStudio.Features.Output;

/// <summary>
/// The view model of the Compiler Output pane: the lines, clear and copy, word wrap, the scroll lock, and the jump to a file link.
/// </summary>
internal sealed partial class OutputViewModel(OutputService output, INavigationService navigation) : ObservableObject
{
	[ObservableProperty]
	private bool _wordWrap;

	[ObservableProperty]
	private bool _autoScroll = true;

	/// <summary>
	/// Gets the lines of the output.
	/// </summary>
	public OutputService Output => output;

	[RelayCommand]
	private void Clear()
		=> output.Clear();

	[RelayCommand]
	private void CopyAll()
	{
		if (output.Lines.Count > 0)
			Clipboard.SetText(output.GetText());
	}

	[RelayCommand]
	private async Task OpenAsync(OutputLine? line)
	{
		if (line?.Target is not { } target)
			return;

		TextPositionRange? range = target.Position is { } position ? new TextPositionRange(position, position) : null;

		_ = await navigation.GoToAsync(new NavigationTarget(target.DocumentUri, range)).ConfigureAwait(true);
	}
}
