using System.Threading;
using System.Threading.Tasks;

namespace TombIDE.Core.CodeEditors;

/// <summary>
/// Finds, checks and starts Visual Studio Code ([SHELL-VSCODE]). The shell asks it instead of starting programs itself, so that the discovery and the prompts that follow are tested with a fake.
/// </summary>
public interface IVsCodeLocator
{
	/// <summary>
	/// Tells whether a path starts Visual Studio Code: the program runs and answers its version.
	/// </summary>
	/// <param name="codePath">The path of the <c>code</c> file, or <c>code</c> for the one on the path.</param>
	/// <param name="cancellationToken">A token that cancels the check.</param>
	/// <returns><see langword="true"/> when it is Visual Studio Code.</returns>
	Task<bool> VerifyAsync(string codePath, CancellationToken cancellationToken = default);

	/// <summary>
	/// Looks for Visual Studio Code: <c>code</c> on the path of the system, then the usual places of its installer.
	/// </summary>
	/// <param name="cancellationToken">A token that cancels the search.</param>
	/// <returns>The path that starts it, or <see langword="null"/> when none does.</returns>
	Task<string?> FindAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Turns the <c>Code.exe</c> that the user picked into the <c>bin\code</c> file that starts it, when that file is Visual Studio Code.
	/// </summary>
	/// <param name="codeExePath">The path of <c>Code.exe</c>.</param>
	/// <param name="cancellationToken">A token that cancels the check.</param>
	/// <returns>The path of <c>bin\code</c>, or <see langword="null"/> when the file is not Visual Studio Code.</returns>
	Task<string?> FromCodeExecutableAsync(string codeExePath, CancellationToken cancellationToken = default);

	/// <summary>
	/// Tells whether the Lua extension (<c>sumneko.lua</c>) is installed in Visual Studio Code.
	/// </summary>
	/// <param name="codePath">The path that starts Visual Studio Code.</param>
	/// <param name="cancellationToken">A token that cancels the check.</param>
	/// <returns><see langword="true"/> when it is installed; <see langword="false"/> when it is not, or when the question could not be asked.</returns>
	Task<bool> IsLuaExtensionInstalledAsync(string codePath, CancellationToken cancellationToken = default);

	/// <summary>
	/// Starts the installation of the Lua extension, which Visual Studio Code carries out in the background.
	/// </summary>
	/// <param name="codePath">The path that starts Visual Studio Code.</param>
	void InstallLuaExtension(string codePath);

	/// <summary>
	/// Opens a folder in Visual Studio Code.
	/// </summary>
	/// <param name="codePath">The path that starts Visual Studio Code.</param>
	/// <param name="folder">The folder.</param>
	void OpenFolder(string codePath, string folder);
}
