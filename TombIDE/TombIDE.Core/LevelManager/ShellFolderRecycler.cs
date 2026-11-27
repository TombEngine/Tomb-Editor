using Nickelony.Toolkit.FileOperations;
using System.IO;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// The recycle bin of Windows, through <see cref="ShellRecycleBin"/> of the Toolkit: no user interface at all, and an item that the shell would delete for good instead of recycling it (a
/// network share, a drive without a recycle bin, an item too large for it) is not deleted: an <see cref="IOException"/> says why. What the user sees is the business of the user interface.
/// </summary>
public sealed class ShellFolderRecycler : IFolderRecycler
{
	/// <inheritdoc/>
	public void Recycle(string folder)
	{
		string path = Path.GetFullPath(folder);

		if (!Directory.Exists(path))
			throw new DirectoryNotFoundException("The folder " + path + " is not there.");

		ShellRecycleBin.Recycle(path);
	}

	/// <inheritdoc/>
	public void RecycleFile(string file)
	{
		string path = Path.GetFullPath(file);

		if (!File.Exists(path))
			throw new FileNotFoundException("The file " + path + " is not there.", path);

		ShellRecycleBin.Recycle(path);
	}
}
