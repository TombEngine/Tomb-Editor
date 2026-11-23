using System.Diagnostics;
using System.IO;

namespace TombIDE.ScriptingStudio.Documents;

/// <summary>
/// What the studio asks of the shell of the operating system: showing a file in its folder.
/// </summary>
/// <remarks>
/// A seam, so the tests do not start Explorer. The studio never reaches for <c>TombIDE.Shared.SharedMethods</c> (T27).
/// </remarks>
internal interface IFileShell
{
	/// <summary>
	/// Shows a file in Explorer, selected in its folder.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	void OpenContainingFolder(string path);

	/// <summary>
	/// Opens a file with the program that Windows associates with it.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	void Open(string path);
}

/// <summary>
/// The shell of Windows: Explorer with the file selected.
/// </summary>
internal sealed class WindowsFileShell : IFileShell
{
	/// <inheritdoc/>
	public void OpenContainingFolder(string path)
	{
		string fullPath = Path.GetFullPath(path);

		_ = Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{fullPath}\"") { UseShellExecute = true });
	}

	/// <inheritdoc/>
	public void Open(string path)
		=> _ = Process.Start(new ProcessStartInfo(Path.GetFullPath(path)) { UseShellExecute = true });
}
