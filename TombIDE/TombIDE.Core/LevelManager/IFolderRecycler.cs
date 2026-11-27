using Microsoft.VisualBasic.FileIO;
using System.IO;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// Moves a folder into the recycle bin of the system, where the user can get it back.
/// </summary>
public interface IFolderRecycler
{
	/// <summary>
	/// Moves a folder with everything in it into the recycle bin.
	/// </summary>
	/// <param name="folder">The folder.</param>
	/// <exception cref="IOException">The folder cannot be moved: a file in it is in use.</exception>
	void Recycle(string folder);

	/// <summary>
	/// Moves a file into the recycle bin.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <exception cref="IOException">The file cannot be moved: it is in use.</exception>
	void RecycleFile(string file);
}

/// <summary>
/// The recycle bin of Windows. A failure is reported as an error and is not shown as a dialog of the shell: what the user sees is the business of the user interface.
/// </summary>
public sealed class ShellFolderRecycler : IFolderRecycler
{
	/// <inheritdoc/>
	public void Recycle(string folder)
		=> FileSystem.DeleteDirectory(folder, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);

	/// <inheritdoc/>
	public void RecycleFile(string file)
		=> FileSystem.DeleteFile(file, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
}
