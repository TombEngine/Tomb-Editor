namespace TombIDE.Core.Launching;

/// <summary>
/// Tells the Windows shell that a file changed, so that Explorer redraws its icon. It is a seam: the Windows implementation calls the shell, and a test records the calls instead.
/// </summary>
public interface IShellChangeNotifier
{
	/// <summary>
	/// Tells the shell that the file at the path was updated (<c>SHCNE_UPDATEITEM</c>), so that the icon of the file is read again.
	/// </summary>
	/// <param name="path">The full path of the file that changed.</param>
	void NotifyItemUpdated(string path);
}
