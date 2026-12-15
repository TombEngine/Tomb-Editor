using Nickelony.Toolkit.Localization;
using System;
using System.IO;
using System.Linq;

namespace TombIDE.Presentation.ProjectSetup;

/// <summary>
/// The checks of a folder that a project is set up in, as the pages of New Project and Import Project show them inline (design V03 to V05: "Validation is inline. Next stays disabled until the
/// name, the location and the engine are valid"). Core checks everything again when the project is made; these checks only keep the page from offering a button that cannot work.
/// </summary>
public static class SetupFolderRules
{
	/// <summary>
	/// Checks a folder that a project creates and fills: it has to be a full path, and it is missing or empty.
	/// </summary>
	/// <param name="path">The folder, as the user typed it.</param>
	/// <param name="text">The texts.</param>
	/// <returns>The text of the problem, or <see langword="null"/> when the folder can be used.</returns>
	public static string? CheckNewFolder(string path, Localizer text)
	{
		string trimmed = path.Trim();

		if (CheckPath(trimmed, text, out string full) is { } problem)
			return problem;

		if (File.Exists(full))
			return text.Format("TombIDE.Shell.Setup.FolderIsFile", full);

		try
		{
			if (Directory.Exists(full) && Directory.EnumerateFileSystemEntries(full).Any())
				return text.Format("TombIDE.Shell.Setup.FolderNotEmpty", full);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return text.Format("TombIDE.Shell.Setup.FolderUnreadable", full);
		}

		return null;
	}

	/// <summary>
	/// Checks a folder that only has to be a usable full path (the levels folder of an import, which exists or is made).
	/// </summary>
	/// <param name="path">The folder, as the user typed it.</param>
	/// <param name="text">The texts.</param>
	/// <returns>The text of the problem, or <see langword="null"/> when the folder can be used.</returns>
	public static string? CheckFolderPath(string path, Localizer text)
	{
		string trimmed = path.Trim();

		if (CheckPath(trimmed, text, out string full) is { } problem)
			return problem;

		return File.Exists(full) ? text.Format("TombIDE.Shell.Setup.FolderIsFile", full) : null;
	}

	private static string? CheckPath(string path, Localizer text, out string full)
	{
		full = string.Empty;

		if (path.Length == 0)
			return text["TombIDE.Shell.Setup.FolderEmpty"];

		try
		{
			if (!Path.IsPathRooted(path) || path.StartsWith(@"\", StringComparison.Ordinal) && !path.StartsWith(@"\\", StringComparison.Ordinal))
				return text["TombIDE.Shell.Setup.FolderNotFull"];

			full = Path.GetFullPath(path);
		}
		catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
		{
			return text["TombIDE.Shell.Setup.FolderInvalid"];
		}

		return null;
	}
}
