using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Threading.Tasks;
using TombLib.Scripting.Wpf.Editor;

namespace TombIDE.ScriptingStudio.Documents.ViewSwitch;

/// <summary>
/// The state of the strip above the text editor of a file that can have a designer: whether the file has one now, and the command that shows it.
/// </summary>
/// <param name="documents">The documents, which tell whether a file has a designer and show it.</param>
/// <param name="view">The text editor.</param>
internal sealed partial class EditorViewSwitchViewModel(DocumentSession documents, ScriptEditorView view) : ObservableObject
{
	[ObservableProperty]
	private bool _isDesignerAvailable;

	/// <summary>
	/// Asks again whether the file has a designer; the answer depends on the text (a language file is one by what it holds).
	/// </summary>
	public void Refresh()
		=> IsDesignerAvailable = documents.FindDesigner(view) is not null;

	[RelayCommand]
	private async Task ViewDesignerAsync()
	{
		if (view.DocumentUri?.LocalPath is not { } path)
			return;

		// The designer opens on what the user sees, so the text that was typed a moment ago is published first.
		await view.DocumentView.PublishPendingEditsAsync().ConfigureAwait(true);
		_ = await documents.ViewDesignerAsync(path).ConfigureAwait(true);
	}
}
