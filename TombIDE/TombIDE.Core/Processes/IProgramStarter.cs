using System.Collections.Generic;
using System.Diagnostics;

namespace TombIDE.Core.Processes;

/// <summary>
/// Starts a program that the user keeps using after it started (the game, a level editor, a code editor) and does not wait for it or read what it writes; for a program whose output is
/// the point, see <c>Nickelony.Toolkit.Subprocess.IProcessRunner</c>. The tests give the services a fake that starts nothing.
/// </summary>
public interface IProgramStarter
{
	/// <summary>
	/// Starts a program through the shell, so that it has its own window and can ask for the rights it needs.
	/// </summary>
	/// <param name="fileName">The path of the program.</param>
	/// <param name="arguments">The arguments, one entry each.</param>
	/// <param name="workingDirectory">The folder to start in, or <see langword="null"/> for the folder of the program.</param>
	/// <exception cref="ProcessStartException">The program could not be started.</exception>
	void Start(string fileName, IReadOnlyList<string> arguments, string? workingDirectory = null);

	/// <summary>
	/// Starts a program as <see cref="Start"/> does and keeps hold of it, so that it can be told from other programs later.
	/// </summary>
	/// <param name="fileName">The path of the program.</param>
	/// <param name="arguments">The arguments, one entry each.</param>
	/// <param name="workingDirectory">The folder to start in, or <see langword="null"/> for the folder of the program.</param>
	/// <returns>The program, which the caller disposes, or <see langword="null"/> when the shell does not tell which one it started.</returns>
	/// <exception cref="ProcessStartException">The program could not be started.</exception>
	Process? StartAndHold(string fileName, IReadOnlyList<string> arguments, string? workingDirectory = null);

	/// <summary>
	/// Shows a folder in the file explorer.
	/// </summary>
	/// <param name="folder">The folder.</param>
	/// <exception cref="ProcessStartException">The explorer could not be started.</exception>
	void OpenFolder(string folder);

	/// <summary>
	/// Opens a file in the program that the shell associates with it, as a double click in the file explorer does.
	/// </summary>
	/// <param name="path">The path of the file.</param>
	/// <exception cref="ProcessStartException">No program could open the file.</exception>
	void OpenFile(string path);

	/// <summary>
	/// Opens an address in the browser of the user.
	/// </summary>
	/// <param name="address">The address.</param>
	/// <exception cref="ProcessStartException">The browser could not be started.</exception>
	void OpenAddress(string address);

	/// <summary>
	/// Shows a file in the file explorer, in its folder and selected.
	/// </summary>
	/// <param name="path">The path of the file.</param>
	/// <exception cref="ProcessStartException">The explorer could not be started.</exception>
	void Reveal(string path);
}
