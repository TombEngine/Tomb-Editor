using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TombLib.Scripting.Reference;

/// <summary>
/// The API reference of a script workspace: the files of its library folders (the API stubs that a language server reads, such as the <c>.API</c> folder that a Lua
/// project lists), listed as modules, read a page of lines at a time and searched by declaration blocks, so a reader gets the part it needs and never the whole reference at once.
/// </summary>
/// <remarks>
/// <para>
/// A module is one file of a library folder, named by its path below the folder without the extension (<c>Objects</c> for <c>.API\Objects.lua</c>). A file or folder whose name
/// starts with a dot is left out: it is a stamp or a setting, not a part of the API. The files are read when they are asked for, so a reference built once follows a regenerated folder.
/// </para>
/// <para>
/// A block is a run of lines without a blank line, which in generated stubs is one declaration with its documentation; a search answers whole blocks, so every match comes with
/// its description, its parameters and its signature.
/// </para>
/// </remarks>
public sealed class ApiReference
{
	/// <summary>The most lines of one block that a search answers; a longer block ends with a line that says how many lines were left out.</summary>
	public const int MaxBlockLines = 80;

	private ApiReference(IReadOnlyList<ApiModule> modules)
		=> Modules = modules;

	/// <summary>Gets the modules, ordered by name.</summary>
	public IReadOnlyList<ApiModule> Modules { get; }

	/// <summary>
	/// Lists the modules of library folders. A folder that does not exist adds nothing; a name that two folders share is written with the name of its folder in front.
	/// </summary>
	/// <param name="folders">The full paths of the library folders.</param>
	/// <returns>The reference.</returns>
	/// <exception cref="IOException">A folder could not be listed.</exception>
	/// <exception cref="UnauthorizedAccessException">A folder could not be listed.</exception>
	public static ApiReference FromFolders(IEnumerable<string> folders)
	{
		List<(string Folder, string Relative, string FilePath)> files = [];

		foreach (string folder in folders.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase))
		{
			if (!Directory.Exists(folder))
				continue;

			foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
			{
				string relative = Path.GetRelativePath(folder, file);

				if (!relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(static part => part.StartsWith('.')))
					files.Add((folder, relative, file));
			}
		}

		HashSet<string> shared = [.. files.GroupBy(static file => NameOf(file.Relative), StringComparer.OrdinalIgnoreCase).Where(static group => group.Count() > 1).Select(static group => group.Key)];
		HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
		List<ApiModule> modules = [];

		foreach ((string folder, string relative, string filePath) in files)
		{
			string name = NameOf(relative);

			if (shared.Contains(name))
				name = Path.GetFileName(folder) + "/" + name;

			if (names.Add(name))
				modules.Add(new ApiModule(name, filePath));
		}

		return new ApiReference([.. modules.OrderBy(static module => module.Name, StringComparer.OrdinalIgnoreCase)]);
	}

	/// <summary>
	/// Finds a module by its name, or by the name of its file with the extension.
	/// </summary>
	/// <param name="name">The name; the case of the letters does not count.</param>
	/// <returns>The module, or <see langword="null"/> when none has the name.</returns>
	public ApiModule? Find(string name)
	{
		string trimmed = name.Trim().Replace('\\', '/');

		return Modules.FirstOrDefault(module => string.Equals(module.Name, trimmed, StringComparison.OrdinalIgnoreCase))
			?? Modules.FirstOrDefault(module => string.Equals(Path.GetFileName(module.FilePath), trimmed, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>
	/// Reads a page of the lines of a module.
	/// </summary>
	/// <param name="module">The module.</param>
	/// <param name="startLine">The first line to read, counted from 0.</param>
	/// <param name="maxLines">The most lines to read; at least one.</param>
	/// <returns>The page, which says where the next one starts.</returns>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="startLine"/> is negative or <paramref name="maxLines"/> is less than one.</exception>
	/// <exception cref="IOException">The file could not be read.</exception>
	/// <exception cref="UnauthorizedAccessException">The file could not be read.</exception>
	public static ApiPage Read(ApiModule module, int startLine, int maxLines)
	{
		ArgumentOutOfRangeException.ThrowIfNegative(startLine);
		ArgumentOutOfRangeException.ThrowIfLessThan(maxLines, 1);

		string[] lines = ReadLines(module);
		int first = Math.Min(startLine, lines.Length);
		int count = Math.Min(maxLines, lines.Length - first);
		int? next = first + count < lines.Length ? first + count : null;

		return new ApiPage(module.Name, string.Join('\n', lines, first, count), first, count, lines.Length, next);
	}

	/// <summary>
	/// Finds the blocks that hold a text, in the order of the modules and of their lines.
	/// </summary>
	/// <param name="text">The text to find; the case of the letters does not count.</param>
	/// <param name="module">The module to search, or <see langword="null"/> for every module.</param>
	/// <param name="maxMatches">The most blocks to answer; at least one.</param>
	/// <returns>The blocks, and whether there are more than the answer holds.</returns>
	/// <exception cref="ArgumentException"><paramref name="text"/> is empty or white space.</exception>
	/// <exception cref="ArgumentOutOfRangeException"><paramref name="maxMatches"/> is less than one.</exception>
	/// <exception cref="IOException">A file could not be read.</exception>
	/// <exception cref="UnauthorizedAccessException">A file could not be read.</exception>
	public ApiSearchResult Search(string text, ApiModule? module, int maxMatches)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(text);
		ArgumentOutOfRangeException.ThrowIfLessThan(maxMatches, 1);

		List<ApiBlock> matches = [];

		foreach (ApiModule searched in module is null ? Modules : [module])
		{
			string[] lines = ReadLines(searched);

			foreach ((int start, int count) in Blocks(lines))
			{
				if (!Enumerable.Range(start, count).Any(index => lines[index].Contains(text, StringComparison.OrdinalIgnoreCase)))
					continue;

				if (matches.Count == maxMatches)
					return new ApiSearchResult(matches, HasMore: true);

				matches.Add(new ApiBlock(searched.Name, start, BlockText(lines, start, count)));
			}
		}

		return new ApiSearchResult(matches, HasMore: false);
	}

	private static string NameOf(string relative)
		=> Path.ChangeExtension(relative, null).Replace('\\', '/');

	private static string[] ReadLines(ApiModule module)
		=> File.ReadAllText(module.FilePath).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

	private static IEnumerable<(int Start, int Count)> Blocks(string[] lines)
	{
		int start = -1;

		for (int index = 0; index <= lines.Length; index++)
		{
			bool isBlank = index == lines.Length || string.IsNullOrWhiteSpace(lines[index]);

			if (!isBlank && start < 0)
			{
				start = index;
			}
			else if (isBlank && start >= 0)
			{
				yield return (start, index - start);
				start = -1;
			}
		}
	}

	private static string BlockText(string[] lines, int start, int count)
	{
		if (count <= MaxBlockLines)
			return string.Join('\n', lines, start, count);

		return string.Join('\n', lines, start, MaxBlockLines) + $"\n... {count - MaxBlockLines} more line(s) of this block; read them with a page of the module.";
	}
}
