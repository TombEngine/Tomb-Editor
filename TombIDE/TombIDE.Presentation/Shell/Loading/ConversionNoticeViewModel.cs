using CommunityToolkit.Mvvm.Input;
using System;
using System.Windows.Input;

namespace TombIDE.Presentation.Shell.Loading;

/// <summary>
/// The notice under the steps of the loading surface when the project file was converted from the format of TombIDE 1.x (design V08, Q11): what happened, and where the original is. Nothing has to be
/// confirmed, because the original is kept.
/// </summary>
public sealed class ConversionNoticeViewModel
{
	/// <summary>
	/// Creates the notice.
	/// </summary>
	/// <param name="title">The first line.</param>
	/// <param name="body">The explanation, which names the backup.</param>
	/// <param name="showBackupText">The text of the button that shows the backup.</param>
	/// <param name="showBackup">What the button does.</param>
	public ConversionNoticeViewModel(string title, string body, string showBackupText, Action showBackup)
	{
		Title = title;
		Body = body;
		ShowBackupText = showBackupText;
		ShowBackupCommand = new RelayCommand(showBackup);
	}

	/// <summary>Gets the first line.</summary>
	public string Title { get; }

	/// <summary>Gets the explanation, which names the backup.</summary>
	public string Body { get; }

	/// <summary>Gets the text of the button that shows the backup in the file explorer.</summary>
	public string ShowBackupText { get; }

	/// <summary>Shows the backup in the file explorer.</summary>
	public ICommand ShowBackupCommand { get; }
}
