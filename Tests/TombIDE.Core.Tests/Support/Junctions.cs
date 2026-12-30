using System.Diagnostics;
using System.Security.Principal;

namespace TombIDE.Core.Tests.Support;

/// <summary>
/// Makes directory junctions for the tests of the code that must not follow links. A junction needs no privilege, where a symbolic link needs one; a machine that cannot make one makes the test
/// inconclusive. A system without junctions gets symbolic links.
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
		if (!OperatingSystem.IsWindows())
		{
			_ = Directory.CreateSymbolicLink(link, target);

			return Directory.Exists(link);
		}

		using var process = Process.Start(new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + link + "\" \"" + target + "\"")
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true
		});

		process?.WaitForExit();

		return process is { ExitCode: 0 } && Directory.Exists(link);
	}

	/// <summary>
	/// Denies the current account every access to a junction itself (not to what it leads to), so the reparse data of the link cannot be read.
	/// </summary>
	/// <param name="link">The path of the junction.</param>
	/// <returns><see langword="true"/> when the entry was made; <see langword="false"/> when <c>icacls</c> was refused.</returns>
	public static bool TryDeny(string link)
		=> RunIcacls("\"" + link + "\" /deny *" + CurrentSid + ":(F) /L");

	/// <summary>
	/// Removes the entry that <see cref="TryDeny"/> made, so that the junction can be deleted.
	/// </summary>
	/// <param name="link">The path of the junction.</param>
	public static void ClearDeny(string link)
	{
		if (Directory.Exists(link))
			_ = RunIcacls("\"" + link + "\" /remove:d *" + CurrentSid + " /L");
	}

	/// <summary>
	/// Removes a junction itself, and what it leads to stays.
	/// </summary>
	/// <param name="link">The path of the junction.</param>
	public static void Delete(string link)
	{
		if (Directory.Exists(link))
			Directory.Delete(link, recursive: false);
	}

	private static string CurrentSid
		=> WindowsIdentity.GetCurrent().User?.Value ?? throw new InvalidOperationException("The current account has no security identifier.");

	private static bool RunIcacls(string arguments)
	{
		using var process = Process.Start(new ProcessStartInfo("icacls.exe", arguments)
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true
		});

		if (process is null)
			return false;

		_ = process.StandardOutput.ReadToEnd();
		process.WaitForExit();

		return process.ExitCode == 0;
	}
}
