using Nickelony.Toolkit.Localization;
using System.Windows.Input;
using TombIDE.Presentation.Shell.Notices;

namespace TombIDE.Presentation.Shell.Updates;

/// <summary>
/// The notice that a newer version of the suite is available, with Update Now and Later. Later hides the notice for the rest of the session; the title bar keeps its button.
/// </summary>
public sealed class UpdateNoticeViewModel : NoticeViewModel
{
	/// <summary>
	/// Creates the notice.
	/// </summary>
	/// <param name="newVersion">The version that is available.</param>
	/// <param name="currentVersion">The installed version.</param>
	/// <param name="updateNow">What Update Now does.</param>
	/// <param name="text">The texts.</param>
	public UpdateNoticeViewModel(string newVersion, string currentVersion, ICommand updateNow, Localizer text)
		: base(NoticeSeverity.Information, text.Format("TombIDE.Shell.TitleBar.UpdateNoticeMessage", newVersion, currentVersion))
	{
		NewVersion = newVersion;
		Title = text.Format("TombIDE.Shell.TitleBar.UpdateNoticeTitle", newVersion);
		IconKey = "General/download";
		Actions =
		[
			new NoticeAction(text["TombIDE.Shell.TitleBar.UpdateNoticeNow"], updateNow, IsDefault: true, IconKey: "General/download", AutomationId: "UpdateNoticeNow"),
			new NoticeAction(text["TombIDE.Shell.TitleBar.UpdateNoticeLater"], DismissCommand, AutomationId: "UpdateNoticeLater")
		];
		AutomationId = "UpdateNotice";
	}

	/// <summary>Gets the version that the notice offers; a newer version makes a new notice.</summary>
	public string NewVersion { get; }
}
