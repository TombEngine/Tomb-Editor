using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace TombIDE.Core.Projects.Persistence;

/// <summary>
/// The name of the project file of a project. The file is named after the project, with every character that a file name cannot have replaced, so that any name that the
/// user types gives a file that Windows accepts. The project keeps its own name as typed; only the file name is sanitized.
/// </summary>
public static class ProjectFileNames
{
	/// <summary>The name that a project gets when nothing of its name is usable as a file name.</summary>
	public const string FallbackName = "Project";

	/// <summary>The longest sanitized name, in characters. The extension is added to it.</summary>
	public const int MaxLength = 100;

	private const char Replacement = '_';

	// The characters that a Windows file name cannot have, besides the control characters.
	private const string InvalidCharacters = "<>:\"/\\|?*";

	private static readonly char[] s_invalidFileNameCharacters = Path.GetInvalidFileNameChars();

	// The names of the devices, which Windows does not let a file have, whatever its extension is. COM and LPT also have the digits with a superscript.
	private static readonly string[] s_reservedNames = BuildReservedNames();

	/// <summary>
	/// Turns a project name into a name that a file can have, without the extension.
	/// </summary>
	/// <param name="projectName">The name of the project, as the user typed it.</param>
	/// <returns>
	/// The name with every character that a file name cannot have replaced by <c>_</c>, without blanks and dots at its ends, shortened to <see cref="MaxLength"/>, and with
	/// <c>_</c> in front when it is the name of a device (<c>CON</c>, <c>NUL</c>, <c>COM1</c>, also with an extension, as in <c>NUL.txt</c>). A name that has nothing usable gives
	/// <see cref="FallbackName"/>. Sanitizing a sanitized name changes nothing.
	/// </returns>
	public static string Sanitize(string projectName)
	{
		var builder = new StringBuilder(projectName.Length);

		foreach (Rune rune in projectName.EnumerateRunes())
			builder.Append(IsAllowed(rune) ? rune.ToString() : Replacement.ToString());

		string name = Trim(builder.ToString());

		if (name.Length == 0)
			return FallbackName;

		// The prefix comes before the shortening, so that sanitizing the result again changes nothing.
		if (IsReserved(name))
			name = Replacement + name;

		if (name.Length > MaxLength)
			name = Trim(Truncate(name, MaxLength));

		return name.Length == 0 ? FallbackName : name;
	}

	/// <summary>
	/// Removes the characters that a file name cannot have (the invalid characters of the file system and the control characters), without replacing them. For a name that the user sees and
	/// that is also a file name (a level, the suggestion for an archive); <see cref="Sanitize"/> is for a name that must be a file name whatever it is.
	/// </summary>
	/// <param name="name">The name.</param>
	/// <returns>The name without those characters.</returns>
	public static string RemoveInvalidCharacters(string name)
		=> string.Concat(name.Where(static character => Array.IndexOf(s_invalidFileNameCharacters, character) < 0));

	/// <summary>
	/// The file name of the project file of a project.
	/// </summary>
	/// <param name="projectName">The name of the project, as the user typed it.</param>
	/// <returns>The sanitized name and <see cref="TrprojFormat.Extension"/>.</returns>
	public static string FileNameFor(string projectName)
		=> Sanitize(projectName) + TrprojFormat.Extension;

	private static bool IsAllowed(Rune rune)
	{
		if (rune == Rune.ReplacementChar || rune.Value == 0x7F)
			return false;

		if (rune.IsBmp && InvalidCharacters.Contains((char)rune.Value, StringComparison.Ordinal))
			return false;

		// Control characters and format characters (the right-to-left override can make an extension read backwards) are not part of a name.
		UnicodeCategory category = Rune.GetUnicodeCategory(rune);

		return category is not (UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.Surrogate or UnicodeCategory.OtherNotAssigned
			or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator);
	}

	// Windows removes the blanks and dots at the end of a name, and a name that starts with blanks is hard to use. Trimming one kind can uncover the other, so it repeats.
	private static string Trim(string name)
	{
		string previous;

		do
		{
			previous = name;
			name = name.Trim().TrimEnd('.', ' ');
		}
		while (name != previous);

		return name;
	}

	// The first characters, without cutting a pair of surrogates in half.
	private static string Truncate(string name, int length)
	{
		int end = length;

		if (char.IsHighSurrogate(name[end - 1]))
			end--;

		return name[..end];
	}

	private static bool IsReserved(string name)
	{
		int dot = name.IndexOf('.', StringComparison.Ordinal);
		string stem = (dot < 0 ? name : name[..dot]).TrimEnd(' ');

		return Array.Exists(s_reservedNames, reserved => string.Equals(reserved, stem, StringComparison.OrdinalIgnoreCase));
	}

	private static string[] BuildReservedNames()
	{
		var names = new List<string> { "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$" };
		string[] digits = ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9", ((char)0x00B9).ToString(), ((char)0x00B2).ToString(), ((char)0x00B3).ToString()];

		foreach (string digit in digits)
		{
			names.Add("COM" + digit);
			names.Add("LPT" + digit);
		}

		return [.. names];
	}
}
