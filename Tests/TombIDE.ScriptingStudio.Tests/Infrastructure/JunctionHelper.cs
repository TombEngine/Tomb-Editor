using System.Diagnostics;
using System.IO;
using System.Security.Principal;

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
		// Only a link is removed: a folder that is not one is never deleted here, whatever it holds.
		if (Directory.Exists(link) && File.GetAttributes(link).HasFlag(FileAttributes.ReparsePoint))
			Directory.Delete(link, recursive: false);
	}

	/// <summary>
	/// Denies the current account every access to a junction itself (not to what it leads to), so the reparse data cannot be read.
	/// </summary>
	/// <param name="link">The path of the junction.</param>
	public static void Deny(string link)
		=> RunIcacls($"\"{link}\" /deny *{CurrentSid}:(F) /L");

	/// <summary>
	/// Denies the current account the creation of files and folders in a folder (what is in it can still be read, changed and deleted), so a write of a new file there fails.
	/// </summary>
	/// <param name="folder">The path of the folder.</param>
	public static void DenyNewFiles(string folder)
		=> RunIcacls($"\"{folder}\" /deny *{CurrentSid}:(WD,AD) /L");

	/// <summary>
	/// Removes the entry that <see cref="Deny"/> or <see cref="DenyNewFiles"/> made, so the junction or the folder can be deleted.
	/// </summary>
	/// <param name="link">The path of the junction or the folder.</param>
	public static void ClearDeny(string link)
	{
		if (Directory.Exists(link))
			RunIcacls($"\"{link}\" /remove:d *{CurrentSid} /L");
	}

	private static string CurrentSid
		=> WindowsIdentity.GetCurrent().User!.Value;

	private static void RunIcacls(string arguments)
	{
		using Process process = Process.Start(new ProcessStartInfo("icacls.exe", arguments) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true })!;

		_ = process.StandardOutput.ReadToEnd();
		process.WaitForExit();

		Assert.AreEqual(0, process.ExitCode, "icacls failed.");
	}
}
