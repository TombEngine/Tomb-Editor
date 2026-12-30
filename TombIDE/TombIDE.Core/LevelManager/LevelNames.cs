using System;
using System.IO;
using System.Linq;
using TombIDE.Core.Projects.Persistence;
using TombLib.Utils;

namespace TombIDE.Core.LevelManager;

/// <summary>
/// The names of a level: the name that the user sees (and that a script entry is named after), and the name of its data file, which is a variable-style name. The rules are
/// those of the legacy IDE, because the scripts of the engines cannot hold other names.
/// </summary>
public static class LevelNames
{
	// The characters that the classic script syntax uses.
	private static readonly char[] s_illegalNameCharacters = [';', '[', ']', '=', ',', '.', '!'];

	private static readonly char[] s_illegalVariableCharacters =
	[
		' ', ';', ':', '(', ')', '[', ']', '{', '}', '<', '>', '=', ',', '.', '!', '-', '+', '*', '?', '/', '\\', '"', '\'', '&', '%', '#', '@', '|', '^', '`', '~', '$'
	];

	/// <summary>
	/// Cleans a level name: the characters that a path cannot have and the characters of the classic script syntax are removed.
	/// </summary>
	/// <param name="levelName">What the user typed.</param>
	/// <returns>The name, or <see langword="null"/> when nothing of it is left.</returns>
	public static string? ValidateName(string? levelName)
	{
		// Trimmed after the characters are removed as well: "Temple !" would end in a space, which Windows drops from the folder name, so the level and its folder would differ.
		string sanitized = RemoveIllegalNameCharacters(ProjectFileNames.RemoveInvalidCharacters((levelName ?? string.Empty).Trim())).Trim();

		return string.IsNullOrWhiteSpace(sanitized) ? null : sanitized;
	}

	/// <summary>
	/// Cleans the name of a data file: it becomes a variable-style name.
	/// </summary>
	/// <param name="dataFileName">What the user typed.</param>
	/// <returns>The name, or <see langword="null"/> when nothing of it is left.</returns>
	public static string? ValidateDataFileName(string? dataFileName)
	{
		string sanitized = MakeVariableName((dataFileName ?? string.Empty).Trim());

		return string.IsNullOrWhiteSpace(sanitized) ? null : sanitized;
	}

	/// <summary>
	/// Suggests the name of the data file of a level: its name with the spaces replaced by underscores.
	/// </summary>
	/// <param name="levelName">The name of the level.</param>
	/// <returns>The suggestion (<c>My Level</c> gives <c>My_Level</c>).</returns>
	public static string SuggestDataFileName(string levelName)
		=> levelName.Trim().Replace(' ', '_');

	/// <summary>
	/// Works out the name of the data file of a level: the one that was asked for, or the suggestion for the name of the level, as a variable-style name.
	/// </summary>
	/// <param name="dataFileName">What was asked for; nothing gives the suggestion.</param>
	/// <param name="levelName">The name of the level.</param>
	/// <returns>The name, or what is wrong with it. It is empty when there is neither a name to clean nor a level name to derive it from.</returns>
	public static DataFileNameChoice ChooseDataFileName(string? dataFileName, string? levelName)
	{
		string wanted = string.IsNullOrWhiteSpace(dataFileName) ? SuggestDataFileName(ValidateName(levelName) ?? string.Empty) : dataFileName;

		if (wanted.Length == 0)
			return new DataFileNameChoice(string.Empty);

		if (ValidateDataFileName(wanted) is not { } cleaned)
			return new DataFileNameChoice(wanted) { Problem = LevelProblem.InvalidDataFileName };

		return new DataFileNameChoice(cleaned) { Problem = IsPlainText(cleaned) ? null : LevelProblem.DataFileNameNotPlainText };
	}

	/// <summary>
	/// Removes the characters of the classic script syntax from a level name.
	/// </summary>
	/// <param name="levelName">The name.</param>
	/// <returns>The name without them.</returns>
	public static string RemoveIllegalNameCharacters(string levelName)
		=> s_illegalNameCharacters.Aggregate(levelName, static (current, character) => current.Replace(character.ToString(), string.Empty));

	/// <summary>
	/// Turns a name into a variable-style name: special characters become underscores, a name that starts with a digit gets an underscore in front, and several underscores in a
	/// row become one.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>The variable-style name.</returns>
	public static string MakeVariableName(string name)
	{
		string result = s_illegalVariableCharacters.Aggregate(name.Trim(), static (current, character) => current.Replace(character.ToString(), "_"));

		if (char.IsDigit(result.FirstOrDefault()))
			result = "_" + result;

		while (result.Contains("__", StringComparison.Ordinal))
			result = result.Replace("__", "_", StringComparison.Ordinal);

		return result;
	}

	/// <summary>
	/// Tells whether a name uses plain English characters only, which the level editor and the scripts of the engines need.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns><see langword="true"/> for letters, digits and the usual punctuation.</returns>
	public static bool IsPlainText(string name)
		=> name.IsANSI();
}

/// <summary>
/// The name of the data file of a level.
/// </summary>
/// <param name="Name">The name without its extension, or what was asked for when it has a problem.</param>
public sealed record DataFileNameChoice(string Name)
{
	/// <summary>What is wrong with the name, or <see langword="null"/> when it can be used.</summary>
	public LevelProblem? Problem { get; init; }
}
