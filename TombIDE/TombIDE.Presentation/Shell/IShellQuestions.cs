using System.Threading.Tasks;

namespace TombIDE.Presentation.Shell;

/// <summary>
/// What the user answers when Visual Studio Code cannot be found.
/// </summary>
public enum VsCodeMissingChoice
{
	/// <summary>Open the download page of Visual Studio Code.</summary>
	Download,

	/// <summary>Browse for <c>Code.exe</c>, for a portable or custom installation.</summary>
	Browse,

	/// <summary>Do nothing.</summary>
	Cancel
}

/// <summary>
/// What the user answers when the Lua extension of Visual Studio Code is not installed.
/// </summary>
public enum LuaExtensionChoice
{
	/// <summary>Install the extension now.</summary>
	Install,

	/// <summary>Open the folder without the extension and ask again next time.</summary>
	NotNow,

	/// <summary>Open the folder without the extension and never ask again.</summary>
	DontAskAgain
}

/// <summary>
/// What the user answers when the project file of an open project was changed by something else ([SHELL-RELOAD]).
/// </summary>
public enum ProjectChangedChoice
{
	/// <summary>Take what the file holds as the open project.</summary>
	Reload,

	/// <summary>Write the open project over the file.</summary>
	KeepMine,

	/// <summary>Change nothing: the file and the open project stay as they are, and the question comes again when the file changes again.</summary>
	NotNow
}

/// <summary>
/// The questions with their own answers that the shell asks ([SHELL-VSCODE], [SHELL-RELOAD]): more than yes and no, so they are not <see cref="IShellPrompts"/>. The WPF layer shows them in the message box of the
/// Toolkit with the buttons of the answers; a test answers them without a window.
/// </summary>
public interface IShellQuestions
{
	/// <summary>
	/// Tells the user that Visual Studio Code was not found and asks what to do.
	/// </summary>
	/// <returns>The choice of the user; closing the box is <see cref="VsCodeMissingChoice.Cancel"/>.</returns>
	Task<VsCodeMissingChoice> AskVsCodeMissingAsync();

	/// <summary>
	/// Tells the user that the Lua extension is missing and asks whether to install it.
	/// </summary>
	/// <returns>The choice of the user; closing the box is <see cref="LuaExtensionChoice.NotNow"/>.</returns>
	Task<LuaExtensionChoice> AskInstallLuaExtensionAsync();

	/// <summary>
	/// Tells the user that the project file of an open project was changed outside TombIDE and asks which version to keep.
	/// </summary>
	/// <param name="projectName">The name of the open project.</param>
	/// <param name="projectFile">The project file that changed.</param>
	/// <returns>The choice of the user; closing the box is <see cref="ProjectChangedChoice.NotNow"/>, which never writes the file.</returns>
	Task<ProjectChangedChoice> AskProjectChangedAsync(string projectName, string projectFile);
}
