using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace TombLib.Workbench.LevelFiles;

/// <summary>
/// Tells which level files a window of Tomb Editor has open. Each window marks its level with a named object of the Windows session, which ends with the window, also after a crash. The mark locks nothing.
/// </summary>
/// <remarks>
/// The name of the mark comes from the full path: a file that is opened through another path (a mapped drive and its network name) is not recognized.
/// </remarks>
public static class OpenLevelFiles
{
	/// <summary>
	/// Tells whether a window has a level file open.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <returns><see langword="true"/> when a window has it open.</returns>
	/// <exception cref="IOException">Windows did not tell.</exception>
	public static bool IsOpen(string path)
	{
		try
		{
			if (!Mutex.TryOpenExisting(GetMarkName(path), out Mutex? mark))
				return false;

			mark.Dispose();

			return true;
		}
		catch (UnauthorizedAccessException)
		{
			// The mark of a window with other rights, such as one that runs as administrator.
			return true;
		}
	}

	/// <summary>
	/// Gets the name of the mark of a level file. The name of a system object holds no backslash and has a limited length, so the path itself is no name.
	/// </summary>
	/// <param name="path">The full path of the file.</param>
	/// <returns>The name.</returns>
	public static string GetMarkName(string path)
	{
		string fullPath = Path.GetFullPath(path);

		if (OperatingSystem.IsWindows())
			fullPath = fullPath.ToUpperInvariant();

		return @"Local\TombEditor.OpenLevel." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(fullPath)));
	}
}
