using Microsoft.Win32;
using System.IO;
using TombLib.WPF;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// The file pickers of the studio: the common dialogs of Windows, behind a seam so the tests answer them.
/// </summary>
internal interface IFileDialogs
{
	/// <summary>
	/// Asks for a file to open.
	/// </summary>
	/// <param name="initialFolder">The folder the dialog starts in.</param>
	/// <param name="title">The title of the dialog.</param>
	/// <returns>The full path of the file, or <see langword="null"/> when the user cancelled.</returns>
	string? ChooseFileToOpen(string initialFolder, string title);

	/// <summary>
	/// Asks for the path a file is saved as.
	/// </summary>
	/// <param name="initialFolder">The folder the dialog starts in.</param>
	/// <param name="suggestedName">The file name the dialog starts with.</param>
	/// <param name="title">The title of the dialog.</param>
	/// <returns>The full path, or <see langword="null"/> when the user cancelled. A file that exists is not asked about: the store refuses a destination that exists, and the studio says so.</returns>
	string? ChooseSavePath(string initialFolder, string suggestedName, string title);
}

/// <summary>
/// The open and save dialogs of Windows.
/// </summary>
internal sealed class WindowsFileDialogs : IFileDialogs
{
	/// <inheritdoc/>
	public string? ChooseFileToOpen(string initialFolder, string title)
	{
		var dialog = new OpenFileDialog
		{
			Title = title,
			InitialDirectory = Directory.Exists(initialFolder) ? initialFolder : string.Empty,
			CheckFileExists = true,
			Multiselect = false
		};

		return dialog.ShowDialog(WPFUtils.GetWindowOwner()) == true ? dialog.FileName : null;
	}

	/// <inheritdoc/>
	public string? ChooseSavePath(string initialFolder, string suggestedName, string title)
	{
		var dialog = new SaveFileDialog
		{
			Title = title,
			InitialDirectory = Directory.Exists(initialFolder) ? initialFolder : string.Empty,
			FileName = suggestedName,
			OverwritePrompt = false
		};

		return dialog.ShowDialog(WPFUtils.GetWindowOwner()) == true ? dialog.FileName : null;
	}
}
