using System.Diagnostics;

namespace TombIDE.Core.Tests.Support;

/// <summary>
/// Makes directory junctions for the tests of the code that must not follow links. A junction needs no privilege, where a symbolic link needs one; a machine that cannot make one makes the test
/// inconclusive.
/// </summary>
internal static class Junctions
{
	/// <summary>
	/// Makes a junction.
	/// </summary>
	/// <param name="link">The path of the junction, which is not there yet.</param>
	/// <param name="target">The folder that it leads to.</param>
	/// <returns><see langword="true"/> when the junction was made.</returns>
	public static bool TryCreate(string link, string target)
	{
		using var process = Process.Start(new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + link + "\" \"" + target + "\"")
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true
		});

		process?.WaitForExit();

		return process is { ExitCode: 0 } && Directory.Exists(link);
	}
}
