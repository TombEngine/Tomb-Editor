using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace TombLib.Scripting.Lua.Server;

/// <summary>
/// Reads the parts of the <c>.luarc.json</c> of a project that the studio itself needs (plan T32): the library folders, whose files are API stubs that the user reads
/// and never edits. Everything else in the file is the language server's.
/// </summary>
/// <remarks>
/// <para>
/// The file is JSON with comments and trailing commas, as the Lua language server reads it. A missing, empty or unreadable file has no library folders; the studio
/// does not report the problem, because the server does.
/// </para>
/// </remarks>
public static class LuaProjectConfiguration
{
	/// <summary>
	/// The name of the configuration file in the root of a Lua binding.
	/// </summary>
	public const string FileName = ".luarc.json";

	private static readonly JsonDocumentOptions s_options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

	/// <summary>
	/// Reads the library folders of the project.
	/// </summary>
	/// <param name="bindingRoot">The full path of the root of the Lua binding, which holds the <c>.luarc.json</c>.</param>
	/// <returns>The full paths of the folders of <c>workspace.library</c>, in order; none when the file names none.</returns>
	public static IReadOnlyList<string> ReadLibraryFolders(string bindingRoot)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(bindingRoot);

		string path = Path.Combine(bindingRoot, FileName);

		if (!File.Exists(path))
			return [];

		try
		{
			using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path), s_options);

			if (document.RootElement.ValueKind != JsonValueKind.Object)
				return [];

			if (!document.RootElement.TryGetProperty("workspace.library", out JsonElement library) && !TryGetNested(document.RootElement, out library))
				return [];

			if (library.ValueKind != JsonValueKind.Array)
				return [];

			var folders = new List<string>();

			foreach (JsonElement entry in library.EnumerateArray())
			{
				if (entry.ValueKind == JsonValueKind.String && entry.GetString() is { Length: > 0 } folder)
					folders.Add(Path.GetFullPath(folder, bindingRoot));
			}

			return folders;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
		{
			// The server reads the same file and reports its own problem; the studio only loses the read-only marking.
			return [];
		}
	}

	/// <summary>
	/// Determines whether a file lies in one of the library folders.
	/// </summary>
	/// <param name="filePath">The full path of the file.</param>
	/// <param name="libraryFolders">The folders from <see cref="ReadLibraryFolders"/>.</param>
	/// <returns><see langword="true"/> when the file is below a library folder.</returns>
	public static bool IsInLibrary(string filePath, IReadOnlyList<string> libraryFolders)
	{
		ArgumentNullException.ThrowIfNull(filePath);
		ArgumentNullException.ThrowIfNull(libraryFolders);

		string full = Path.GetFullPath(filePath);

		foreach (string folder in libraryFolders)
		{
			string prefix = Path.TrimEndingDirectorySeparator(folder) + Path.DirectorySeparatorChar;

			if (full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
				return true;
		}

		return false;
	}

	// The nested form: { "workspace": { "library": [ ... ] } }.
	private static bool TryGetNested(JsonElement root, out JsonElement library)
	{
		library = default;

		return root.TryGetProperty("workspace", out JsonElement workspace) && workspace.ValueKind == JsonValueKind.Object && workspace.TryGetProperty("library", out library);
	}
}
