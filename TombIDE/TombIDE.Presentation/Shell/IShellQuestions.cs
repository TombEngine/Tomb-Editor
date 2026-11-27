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
/// The questions with their own answers that the shell asks ([SHELL-VSCODE]): more than yes and no, so they are not <see cref="IShellPrompts"/>. The WPF layer shows them in the message box of the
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
}
