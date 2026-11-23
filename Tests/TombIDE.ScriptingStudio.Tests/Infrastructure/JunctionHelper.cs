using System.Diagnostics;
using System.IO;

namespace TombIDE.ScriptingStudio.Tests.Infrastructure;

/// <summary>
/// Makes and removes a directory junction, which needs no privilege (a symbolic link does), so a test can put a link in a folder.
/// </summary>
internal static class JunctionHelper
{
	/// <summary>
	/// Makes a junction.
	/// </summary>
	/// <param name="link">The path of the junction; it must not exist.</param>
	/// <param name="target">The folder that it leads to.</param>
	public static void Create(string link, string target)
	{
		using Process process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true })!;

		_ = process.StandardOutput.ReadToEnd();
		process.WaitForExit();

		Assert.AreEqual(0, process.ExitCode, "The junction was not made.");
	}

	/// <summary>
	/// Removes a junction without touching what it leads to.
	/// </summary>
	/// <param name="link">The path of the junction.</param>
	public static void Delete(string link)
	{
		if (Directory.Exists(link))
			Directory.Delete(link, recursive: false);
	}
}
