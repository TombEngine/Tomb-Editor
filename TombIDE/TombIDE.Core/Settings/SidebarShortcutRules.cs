using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using TombIDE.Core.Projects;

namespace TombIDE.Core.Settings;

/// <summary>
/// The rules of the program shortcuts of the sidebar ([SHELL-SHORTCUTS]): the tools of the suite that a new user starts with, no duplicates, removal and order, how a program is named, and the
/// FLEP shortcut of the engines that have FLEP. Each rule takes a list and gives a new one; the sidebar keeps the list in the settings.
/// </summary>
public static class SidebarShortcutRules
{
	private const string FlepFileName = "flep.exe";

	/// <summary>
	/// Gets the shortcuts that the sidebar is seeded with when the user never changed them: the level editor, the wad tool and the sound tool of the suite, which are next to the IDE.
	/// </summary>
	/// <param name="programDirectory">The folder of the IDE.</param>
	/// <returns>The full paths, in order.</returns>
	public static IReadOnlyList<string> GetDefaults(string programDirectory)
		=> [Path.Combine(programDirectory, "TombEditor.exe"), Path.Combine(programDirectory, "WadTool.exe"), Path.Combine(programDirectory, "SoundTool.exe")];

	/// <summary>
	/// Adds a program at the end of the list. A program that is on the list is not added again (the comparison ignores the case, as a path does on Windows).
	/// </summary>
	/// <param name="shortcuts">The list.</param>
	/// <param name="path">The program.</param>
	/// <param name="result">The list with the program, or the same list when it was there.</param>
	/// <returns><see langword="true"/> when the program was added; <see langword="false"/> when it was a duplicate.</returns>
	public static bool TryAdd(IReadOnlyList<string> shortcuts, string path, out IReadOnlyList<string> result)
	{
		if (shortcuts.Any(existing => IsSame(existing, path)))
		{
			result = shortcuts;

			return false;
		}

		result = [.. shortcuts, Path.GetFullPath(path)];

		return true;
	}

	/// <summary>
	/// Takes a program off the list.
	/// </summary>
	/// <param name="shortcuts">The list.</param>
	/// <param name="path">The program.</param>
	/// <returns>The list without the program.</returns>
	public static IReadOnlyList<string> Remove(IReadOnlyList<string> shortcuts, string path)
		=> [.. shortcuts.Where(existing => !IsSame(existing, path))];

	/// <summary>
	/// Moves a program to a place in the list, as the user drags it. The place is clamped to the list.
	/// </summary>
	/// <param name="shortcuts">The list.</param>
	/// <param name="path">The program.</param>
	/// <param name="index">The place that the program has afterwards.</param>
	/// <returns>The list with the program at its new place; the same list when it is not on it.</returns>
	public static IReadOnlyList<string> Move(IReadOnlyList<string> shortcuts, string path, int index)
	{
		int from = shortcuts.ToList().FindIndex(existing => IsSame(existing, path));

		if (from < 0)
			return shortcuts;

		List<string> moved = [.. shortcuts];
		string item = moved[from];

		moved.RemoveAt(from);
		moved.Insert(Math.Clamp(index, 0, moved.Count), item);

		return moved;
	}

	/// <summary>
	/// Gets the name that a program is shown by: the product name of the program, "name (Batch File)" for a batch file, or the name of the file for a program that has no product name.
	/// </summary>
	/// <param name="path">The program.</param>
	/// <returns>The name.</returns>
	public static string GetDisplayName(string path)
	{
		string fileName = Path.GetFileNameWithoutExtension(path);

		if (string.Equals(Path.GetExtension(path), ".bat", StringComparison.OrdinalIgnoreCase))
			return fileName + " (Batch File)";

		try
		{
			string? product = FileVersionInfo.GetVersionInfo(path).ProductName;

			return string.IsNullOrWhiteSpace(product) ? fileName : product;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return fileName;
		}
	}

	/// <summary>
	/// Finds the FLEP program of a project: only an engine that has FLEP offers it, and only when the file is in the engine folder of the project.
	/// </summary>
	/// <param name="project">The project.</param>
	/// <returns>The path of <c>flep.exe</c>, or <see langword="null"/> when the engine has no FLEP or the file is not there.</returns>
	public static string? FindFlep(Project project)
	{
		if (!project.Engine.Features.Flep)
			return null;

		string path = Path.Combine(project.EngineRoot, FlepFileName);

		return File.Exists(path) ? path : null;
	}

	private static bool IsSame(string first, string second)
		=> string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), StringComparison.OrdinalIgnoreCase);
}
