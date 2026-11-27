using System.IO;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// Moves a folder into the recycle bin of the system, where the user can get it back.
/// </summary>
public interface IFolderRecycler
{
	/// <summary>
	/// Moves a folder with everything in it into the recycle bin. A folder that cannot go into the recycle bin is left as it is: it is never deleted for good instead.
	/// </summary>
	/// <param name="folder">The folder.</param>
	/// <exception cref="IOException">The folder cannot be moved: a file in it is in use, or its drive has no recycle bin that can take it.</exception>
	void Recycle(string folder);

	/// <summary>
	/// Moves a file into the recycle bin. A file that cannot go into the recycle bin is left as it is: it is never deleted for good instead.
	/// </summary>
	/// <param name="file">The file.</param>
	/// <exception cref="IOException">The file cannot be moved: it is in use, or its drive has no recycle bin that can take it.</exception>
	void RecycleFile(string file);
}
