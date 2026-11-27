using Nickelony.Toolkit.Dialogs;
using TombIDE.Presentation.Localization;

namespace TombIDE.Presentation.Shell.Reload;

/// <summary>
/// The question that the shell asks when the project file of an open project was changed by something else (plan step 4.7, [SHELL-RELOAD]): Reload takes what the file holds, Keep Mine writes the
/// open project over it. Closing the dialog keeps the open project. Edits of the documents of the studio are asked by the Changed on Disk pane of the studio, not here.
/// </summary>
public sealed class ReloadProjectViewModel : DialogViewModelBase<bool>
{
	/// <summary>
	/// Creates the dialog.
	/// </summary>
	/// <param name="projectName">The name of the project that is open.</param>
	/// <param name="projectFile">The project file that changed.</param>
	/// <param name="text">The texts.</param>
	public ReloadProjectViewModel(string projectName, string projectFile, ILocalizer text)
		: base(dismissedResult: false)
	{
		Message = text.Format("Shell.Reload.Message", projectName);
		File = projectFile;
		Question = text["Shell.Reload.Question"];

		Title = text["Shell.Reload.Title"];
		AcceptText = text["Shell.Reload.Reload"];
		CancelText = text["Shell.Reload.Keep"];
	}

	/// <summary>Gets the sentence that says what happened.</summary>
	public string Message { get; }

	/// <summary>Gets the path of the project file that changed.</summary>
	public string File { get; }

	/// <summary>Gets the sentence that explains the two buttons.</summary>
	public string Question { get; }

	/// <inheritdoc/>
	protected override bool GetAcceptedResult()
		=> true;
}
