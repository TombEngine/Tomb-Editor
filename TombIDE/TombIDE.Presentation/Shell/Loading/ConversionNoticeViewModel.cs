using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Windows.Input;

namespace TombIDE.Presentation.Shell.Loading;

/// <summary>
/// The notice that the project file was converted from the format of TombIDE 1.x, or that a backup was made (design V08, V09, Q11): what happened, and where the original is. It is shown at the top
/// of the first page of the session and stays there until the user dismisses it; nothing has to be confirmed before the project opens, because the original is kept. A dismissed notice does not
/// come back, and the next opening finds a project file that is converted already.
/// </summary>
public sealed class ConversionNoticeViewModel : ObservableObject
{
	private bool _isDismissed;

	/// <summary>
	/// Creates the notice.
	/// </summary>
	/// <param name="title">The first line.</param>
	/// <param name="body">The explanation, which names the backup.</param>
	/// <param name="showBackupText">The text of the button that shows the backup.</param>
	/// <param name="dismissText">The text of the button that dismisses the notice.</param>
	/// <param name="showBackup">What the Show Backup button does.</param>
	public ConversionNoticeViewModel(string title, string body, string showBackupText, string dismissText, Action showBackup)
	{
		Title = title;
		Body = body;
		ShowBackupText = showBackupText;
		DismissText = dismissText;
		ShowBackupCommand = new RelayCommand(showBackup);
		DismissCommand = new RelayCommand(() => IsDismissed = true);
	}

	/// <summary>Gets the first line.</summary>
	public string Title { get; }

	/// <summary>Gets the explanation, which names the backup.</summary>
	public string Body { get; }

	/// <summary>Gets the text of the button that shows the backup in the file explorer.</summary>
	public string ShowBackupText { get; }

	/// <summary>Gets the text of the button that dismisses the notice.</summary>
	public string DismissText { get; }

	/// <summary>Gets a value indicating whether the user dismissed the notice; the view hides it then.</summary>
	public bool IsDismissed
	{
		get => _isDismissed;
		private set => SetProperty(ref _isDismissed, value);
	}

	/// <summary>Shows the backup in the file explorer.</summary>
	public ICommand ShowBackupCommand { get; }

	/// <summary>Dismisses the notice for this session.</summary>
	public ICommand DismissCommand { get; }
}
