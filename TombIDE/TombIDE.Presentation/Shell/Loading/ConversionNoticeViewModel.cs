using CommunityToolkit.Mvvm.Input;
using System;
using TombIDE.Presentation.Shell.Notices;

namespace TombIDE.Presentation.Shell.Loading;

/// <summary>
/// The notice that the project file was converted from the format of TombIDE 1.x, or that a backup was made (design V08, V09, Q11): what happened, and where the original is. It is shown at the top
/// of the first page of the session and stays there until the user dismisses it; nothing has to be confirmed before the project opens, because the original is kept. A dismissed notice does not
/// come back, and the next opening finds a project file that is converted already. It is a <see cref="NoticeViewModel"/>, so it shows in the notice that every page shares (design U20).
/// </summary>
public sealed class ConversionNoticeViewModel : NoticeViewModel
{
	/// <summary>
	/// Creates the notice.
	/// </summary>
	/// <param name="title">The first line.</param>
	/// <param name="body">The explanation, which names the backup.</param>
	/// <param name="showBackupText">The text of the button that shows the backup.</param>
	/// <param name="dismissText">The text of the button that dismisses the notice.</param>
	/// <param name="showBackup">What the Show Backup button does.</param>
	public ConversionNoticeViewModel(string title, string body, string showBackupText, string dismissText, Action showBackup)
		: base(NoticeSeverity.Information, body)
	{
		Title = title;
		AutomationId = "ConversionNotice";
		Actions =
		[
			new NoticeAction(showBackupText, new RelayCommand(showBackup), IconKey: "General/folder", AutomationId: "ShowBackup"),
			new NoticeAction(dismissText, DismissCommand, AutomationId: "DismissNotice")
		];
	}
}
