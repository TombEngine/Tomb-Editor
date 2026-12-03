using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.ColorThemes;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TombLib.Scripting.Wpf.Theming;

/// <summary>
/// Reads the themes of the bundled folder (listed in its <c>themes.json</c>) and of the user's folder (any Visual Studio Code colour
/// theme file, or the theme files of a <c>.vsix</c> extension) into catalog entries. A file that cannot be read becomes an issue
/// with its place of fault and is skipped; nothing here throws for a bad file.
/// </summary>
public static partial class ScriptThemeLoader
{
	/// <summary>
	/// The name of the manifest of the bundled folder.
	/// </summary>
	public const string ManifestFileName = "themes.json";

	/// <summary>
	/// The most bytes that the files of one <c>.vsix</c> may unpack to (the sizes that the archive declares; the inflater stops at the
	/// declared size, so a header that lies cannot write more). A theme file is tens of kilobytes; the limit keeps a hostile archive from
	/// filling the disk.
	/// </summary>
	public const long MaxExtractedBytes = 64L * 1024 * 1024;

	/// <summary>
	/// The most entries of the <c>extension</c> folder that one <c>.vsix</c> may hold. A theme extension has a few dozen files; an
	/// archive of hundreds of thousands of tiny ones would only fill the disk with files.
	/// </summary>
	public const int MaxExtractedEntries = 2000;

	private const string ExtractedMarker = ".extracted";
	private const string UnfinishedPrefix = ".unfinished-";

	private static readonly JsonDocumentOptions s_jsonOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

	/// <summary>
	/// Reads the bundled themes.
	/// </summary>
	/// <param name="folder">The folder that holds <c>themes.json</c> and the theme files.</param>
	/// <param name="logger">Receives a warning for each theme that cannot be read.</param>
	/// <returns>The themes in the order of the manifest, the issues, and the default theme identities of the manifest.</returns>
	public static BundledThemes ReadBundled(string folder, ILogger? logger = null)
	{
		logger ??= NullLogger.Instance;

		List<ScriptTheme> themes = [];
		List<ScriptThemeIssue> issues = [];
		string manifestPath = Path.Combine(folder, ManifestFileName);

		JsonDocument manifest;

		try
		{
			manifest = JsonDocument.Parse(File.ReadAllText(manifestPath), s_jsonOptions);
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
		{
			AddIssue(issues, logger, new ScriptThemeIssue(manifestPath, "The theme manifest cannot be read: " + exception.Message, GetLine(exception), GetColumn(exception)));

			return new BundledThemes([], issues, null, null);
		}

		using (manifest)
		{
			JsonElement root = manifest.RootElement;
			ColorThemeReader reader = new(logger);
			HashSet<string> ids = new(StringComparer.OrdinalIgnoreCase);

			if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("themes", out JsonElement entries) && entries.ValueKind == JsonValueKind.Array)
			{
				foreach (JsonElement entry in entries.EnumerateArray())
					ReadManifestEntry(entry, folder, manifestPath, reader, ids, themes, issues, logger);
			}
			else
			{
				AddIssue(issues, logger, new ScriptThemeIssue(manifestPath, "The theme manifest has no 'themes' list."));
			}

			string? dark = null;
			string? light = null;

			if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("defaults", out JsonElement defaults) && defaults.ValueKind == JsonValueKind.Object)
			{
				dark = ReadString(defaults, "dark");
				light = ReadString(defaults, "light");
			}

			return new BundledThemes(themes, issues, dark, light);
		}
	}

	/// <summary>
	/// Reads the themes of the user's folder: every <c>.json</c> colour theme file and every <c>.vsix</c> extension in it (the folder
	/// itself, not its subfolders).
	/// </summary>
	/// <param name="folder">The user's themes folder; a folder that does not exist has no themes and is no issue.</param>
	/// <param name="extractionFolder">
	/// Where the files of a <c>.vsix</c> go, because the includes of a theme are read from disk: a folder for each file and its stamp,
	/// unpacked again when files of it are gone, and deleted when its file changed or was removed. It belongs to this loader alone.
	/// </param>
	/// <param name="logger">Receives a warning for each file that cannot be read.</param>
	/// <returns>The themes ordered by origin and label, and the issues.</returns>
	public static UserThemes ReadUser(string folder, string extractionFolder, ILogger? logger = null)
	{
		logger ??= NullLogger.Instance;

		List<ScriptTheme> themes = [];
		List<ScriptThemeIssue> issues = [];

		if (!Directory.Exists(folder))
			return new UserThemes(themes, issues);

		ColorThemeReader reader = new(logger);
		HashSet<string> ids = new(StringComparer.OrdinalIgnoreCase);
		HashSet<string> extractions = new(StringComparer.OrdinalIgnoreCase);
		string[] files;

		try
		{
			files = [.. Directory.EnumerateFiles(folder).Order(StringComparer.OrdinalIgnoreCase)];
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			AddIssue(issues, logger, new ScriptThemeIssue(folder, "The themes folder cannot be read: " + exception.Message));

			return new UserThemes(themes, issues);
		}

		foreach (string file in files)
		{
			string extension = Path.GetExtension(file);

			if (extension.Equals(".json", StringComparison.OrdinalIgnoreCase))
			{
				ReadUserJson(file, reader, ids, themes, issues, logger);
			}
			else if (extension.Equals(".vsix", StringComparison.OrdinalIgnoreCase))
			{
				extractions.Add(GetExtractionKey(file));

				ReadVsix(file, extractionFolder, reader, ids, themes, issues, logger);
			}
		}

		RemoveStaleExtractions(extractionFolder, extractions, logger);

		return new UserThemes([.. themes.OrderBy(static theme => theme.Origin, StringComparer.OrdinalIgnoreCase).ThenBy(static theme => theme.Label, StringComparer.OrdinalIgnoreCase)], issues);
	}

	private static void ReadManifestEntry(
		JsonElement entry,
		string folder,
		string manifestPath,
		ColorThemeReader reader,
		HashSet<string> ids,
		List<ScriptTheme> themes,
		List<ScriptThemeIssue> issues,
		ILogger logger)
	{
		string? id = ReadString(entry, "id");
		string? label = ReadString(entry, "label");
		string? path = ReadString(entry, "path");
		string? uiTheme = ReadString(entry, "uiTheme");
		string origin = ReadString(entry, "origin") ?? "Bundled";

		if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(label) || string.IsNullOrWhiteSpace(path))
		{
			AddIssue(issues, logger, new ScriptThemeIssue(manifestPath, $"A theme entry needs an id, a label and a path ({entry.GetRawText()})."));

			return;
		}

		if (!ScriptThemeKinds.TryParse(uiTheme, out ColorThemeKind? kind))
		{
			AddIssue(issues, logger, new ScriptThemeIssue(manifestPath, $"The theme '{id}' has the uiTheme '{uiTheme}', which is none of vs, vs-dark, hc-black and hc-light."));

			return;
		}

		if (!ids.Add(id))
		{
			AddIssue(issues, logger, new ScriptThemeIssue(manifestPath, $"The theme id '{id}' is used twice."));

			return;
		}

		string themePath = Path.GetFullPath(Path.Combine(folder, path));

		if (!IsInside(folder, themePath))
		{
			AddIssue(issues, logger, new ScriptThemeIssue(manifestPath, $"The path of the theme '{id}' leaves the themes folder."));

			return;
		}

		if (TryRead(reader, themePath, kind, issues, logger) is { } theme)
			themes.Add(new ScriptTheme(id, label, origin, kind.Value, theme, themePath, IsBundled: true));
	}

	// The includes of a dropped theme are read from wherever they point, like those of a bundled or extension theme: the files are
	// parsed as themes only, and the user put the theme in their own folder.
	private static void ReadUserJson(string file, ColorThemeReader reader, HashSet<string> ids, List<ScriptTheme> themes, List<ScriptThemeIssue> issues, ILogger logger)
	{
		if (TryRead(reader, file, null, issues, logger) is not { } theme)
			return;

		string name = Path.GetFileNameWithoutExtension(file);
		string label = string.IsNullOrWhiteSpace(theme.Name) ? name : theme.Name;
		string id = "user." + name.ToLowerInvariant();

		if (!ids.Add(id))
		{
			AddIssue(issues, logger, new ScriptThemeIssue(file, $"The theme id '{id}' is used by another file, so this theme cannot be selected."));

			return;
		}

		themes.Add(new ScriptTheme(id, label, ScriptTheme.UserOrigin, theme.Kind, theme, file, IsBundled: false));
	}

	// A .vsix is a ZIP whose package.json lists contributes.themes; the theme files go to disk first, because includes are files.
	private static void ReadVsix(string file, string extractionFolder, ColorThemeReader reader, HashSet<string> ids, List<ScriptTheme> themes, List<ScriptThemeIssue> issues, ILogger logger)
	{
		string name = Path.GetFileNameWithoutExtension(file);

		try
		{
			string root = ExtractVsix(file, extractionFolder);
			string packagePath = Path.Combine(root, "package.json");

			if (!File.Exists(packagePath))
			{
				AddIssue(issues, logger, new ScriptThemeIssue(file, "The extension has no package.json."));

				return;
			}

			using JsonDocument package = JsonDocument.Parse(File.ReadAllText(packagePath), s_jsonOptions);
			JsonElement manifest = package.RootElement;

			if (manifest.ValueKind != JsonValueKind.Object || !manifest.TryGetProperty("contributes", out JsonElement contributes)
				|| contributes.ValueKind != JsonValueKind.Object || !contributes.TryGetProperty("themes", out JsonElement entries) || entries.ValueKind != JsonValueKind.Array)
			{
				AddIssue(issues, logger, new ScriptThemeIssue(file, "The extension contributes no colour theme (package.json has no contributes.themes)."));

				return;
			}

			Dictionary<string, string> strings = ReadStrings(root);
			string origin = Localize(ReadString(manifest, "displayName"), strings) ?? name;
			int index = 0;

			foreach (JsonElement entry in entries.EnumerateArray())
			{
				index++;

				string? path = ReadString(entry, "path");
				string label = Localize(ReadString(entry, "label"), strings) ?? $"{name} {index}";

				if (string.IsNullOrWhiteSpace(path) || !ScriptThemeKinds.TryParse(ReadString(entry, "uiTheme") ?? "vs-dark", out ColorThemeKind? kind))
				{
					AddIssue(issues, logger, new ScriptThemeIssue(packagePath, $"The theme '{label}' needs a path and a uiTheme of vs, vs-dark, hc-black or hc-light."));

					continue;
				}

				string themePath = Path.GetFullPath(Path.Combine(root, path));

				if (!IsInside(root, themePath))
				{
					AddIssue(issues, logger, new ScriptThemeIssue(packagePath, $"The path of the theme '{label}' leaves the extension."));

					continue;
				}

				if (TryRead(reader, themePath, kind, issues, logger) is not { } theme)
					continue;

				string id = $"user.{name.ToLowerInvariant()}.{Slug(label)}";

				if (!ids.Add(id))
				{
					AddIssue(issues, logger, new ScriptThemeIssue(packagePath, $"The theme id '{id}' is used twice, so the theme '{label}' cannot be selected."));

					continue;
				}

				themes.Add(new ScriptTheme(id, label, origin, kind.Value, theme, themePath, IsBundled: false));
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
		{
			AddIssue(issues, logger, new ScriptThemeIssue(file, "The extension cannot be read: " + exception.Message, GetLine(exception), GetColumn(exception)));
		}
	}

	private static string GetExtractionKey(string file)
	{
		FileInfo info = new(file);

		return $"{Path.GetFileNameWithoutExtension(file)}-{info.Length:x}-{info.LastWriteTimeUtc.Ticks:x}";
	}

	// The extension folder of the archive goes to a folder named after the file and its stamp, once; the folder is returned. A folder
	// that a cleaner of the temporary files (or the user) emptied in part is unpacked again, because the marker alone proves nothing.
	private static string ExtractVsix(string file, string extractionFolder)
	{
		string target = Path.Combine(extractionFolder, GetExtractionKey(file));
		string extension = Path.Combine(target, "extension");

		if (IsExtractionIntact(target))
			return extension;

		DeleteFolder(target);
		Directory.CreateDirectory(extractionFolder);

		// The archive unpacks beside the target and moves in as a whole, so no reader (this process or another) sees half of it.
		string staging = Path.Combine(extractionFolder, UnfinishedPrefix + Guid.NewGuid().ToString("N"));

		try
		{
			ExtractEntries(file, staging);

			Directory.Move(staging, target);
		}
		catch (IOException) when (IsExtractionIntact(target))
		{
			// Another process unpacked the same file first.
		}
		finally
		{
			DeleteFolder(staging);
		}

		return extension;
	}

	// The checks come before the first write, so an archive that is refused leaves nothing on the disk.
	private static void ExtractEntries(string file, string staging)
	{
		using ZipArchive archive = ZipFile.OpenRead(file);

		string stagingRoot = Path.GetFullPath(staging) + Path.DirectorySeparatorChar;
		List<(ZipArchiveEntry Entry, string Destination)> files = [];
		long total = 0;

		foreach (ZipArchiveEntry entry in archive.Entries)
		{
			// Only the extension folder matters; a path that would leave the target is refused, not skipped, because it is hostile.
			if (entry.FullName.EndsWith('/') || !entry.FullName.StartsWith("extension/", StringComparison.OrdinalIgnoreCase))
				continue;

			string destination = Path.GetFullPath(Path.Combine(staging, entry.FullName));

			if (!destination.StartsWith(stagingRoot, StringComparison.OrdinalIgnoreCase))
				throw new InvalidDataException($"The entry '{entry.FullName}' leaves the extension folder.");

			if (files.Count >= MaxExtractedEntries)
				throw new InvalidDataException($"The extension holds more than {MaxExtractedEntries} files.");

			total += entry.Length;

			if (total > MaxExtractedBytes)
				throw new InvalidDataException($"The extension is larger than {MaxExtractedBytes / (1024 * 1024)} MB unpacked.");

			files.Add((entry, destination));
		}

		Directory.CreateDirectory(staging);

		foreach ((ZipArchiveEntry entry, string destination) in files)
		{
			Directory.CreateDirectory(Path.GetDirectoryName(destination) ?? staging);
			entry.ExtractToFile(destination, overwrite: true);
		}

		// The marker records what was unpacked, so a later read can tell that files are gone.
		File.WriteAllText(Path.Combine(staging, ExtractedMarker), $"{files.Count} {total}");
	}

	// The marker says how many files of which total size the unpacking wrote; a folder that holds less is not trusted.
	private static bool IsExtractionIntact(string target)
	{
		try
		{
			string marker = Path.Combine(target, ExtractedMarker);
			string extension = Path.Combine(target, "extension");

			if (!File.Exists(marker) || !Directory.Exists(extension))
				return false;

			string[] recorded = File.ReadAllText(marker).Split(' ');

			if (recorded.Length != 2 || !int.TryParse(recorded[0], out int count) || !long.TryParse(recorded[1], out long bytes))
				return false;

			int found = 0;
			long size = 0;

			foreach (string path in Directory.EnumerateFiles(extension, "*", SearchOption.AllDirectories))
			{
				found++;
				size += new FileInfo(path).Length;
			}

			return found == count && size == bytes;
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}

	// An old stamp is never read again: delete the folders of files that changed or went away, and the leftovers of an interrupted
	// unpacking. Only a folder this loader made (it has the marker, or the prefix of an unfinished one) is touched.
	private static void RemoveStaleExtractions(string extractionFolder, HashSet<string> live, ILogger logger)
	{
		if (!Directory.Exists(extractionFolder))
			return;

		try
		{
			foreach (string folder in Directory.EnumerateDirectories(extractionFolder))
			{
				string name = Path.GetFileName(folder);

				if (live.Contains(name))
					continue;

				bool isUnfinished = name.StartsWith(UnfinishedPrefix, StringComparison.Ordinal);

				// An unpacking of another process may be running right now, so only an old unfinished folder is a leftover.
				if (isUnfinished ? DateTime.UtcNow - Directory.GetCreationTimeUtc(folder) > TimeSpan.FromHours(1) : File.Exists(Path.Combine(folder, ExtractedMarker)))
					DeleteFolder(folder);
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			logger.LogInformation(exception, "The old extensions in '{Folder}' could not be cleaned up.", extractionFolder);
		}
	}

	private static void DeleteFolder(string folder)
	{
		if (Directory.Exists(folder))
			Directory.Delete(folder, recursive: true);
	}

	private static Dictionary<string, string> ReadStrings(string root)
	{
		Dictionary<string, string> strings = new(StringComparer.Ordinal);
		string path = Path.Combine(root, "package.nls.json");

		if (!File.Exists(path))
			return strings;

		try
		{
			using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path), s_jsonOptions);

			if (document.RootElement.ValueKind == JsonValueKind.Object)
			{
				foreach (JsonProperty property in document.RootElement.EnumerateObject())
				{
					if (property.Value.ValueKind == JsonValueKind.String && property.Value.GetString() is { } text)
						strings[property.Name] = text;
				}
			}
		}
		catch (JsonException)
		{
			// The labels fall back to their keys.
		}

		return strings;
	}

	// A label of the form %key% is looked up in package.nls.json.
	private static string? Localize(string? text, Dictionary<string, string> strings)
	{
		if (text is { Length: > 2 } && text[0] == '%' && text[^1] == '%')
			return strings.TryGetValue(text[1..^1], out string? value) ? value : text[1..^1];

		return text;
	}

	private static ColorTheme? TryRead(ColorThemeReader reader, string path, ColorThemeKind? kind, List<ScriptThemeIssue> issues, ILogger logger)
	{
		ColorThemeReadResult result = reader.ReadFile(path, kind);

		if (result.Issue is not { } fault)
			return result.Theme;

		AddIssue(issues, logger, new ScriptThemeIssue(fault.FilePath ?? path, fault.Message, fault.LineNumber, fault.ColumnNumber));

		return null;
	}

	private static void AddIssue(List<ScriptThemeIssue> issues, ILogger logger, ScriptThemeIssue issue)
	{
		logger.LogWarning("A colour theme was skipped: {Issue}", issue);
		issues.Add(issue);
	}

	private static string? ReadString(JsonElement element, string name)
		=> element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

	private static bool IsInside(string folder, string path)
		=> path.StartsWith(Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

	private static int GetLine(Exception exception)
		=> exception is JsonException { LineNumber: { } line } ? (int)line + 1 : 0;

	private static int GetColumn(Exception exception)
		=> exception is JsonException { BytePositionInLine: { } column } ? (int)column + 1 : 0;

	private static string Slug(string text)
	{
		StringBuilder slug = new();

		foreach (char character in text.ToLowerInvariant())
			slug.Append(char.IsLetterOrDigit(character) ? character : '-');

		return RepeatedDash().Replace(slug.ToString(), "-").Trim('-');
	}

	[GeneratedRegex("-{2,}")]
	private static partial Regex RepeatedDash();

	/// <summary>
	/// The result of reading the bundled folder.
	/// </summary>
	/// <param name="Themes">The themes in the order of the manifest.</param>
	/// <param name="Issues">The entries that could not be used.</param>
	/// <param name="DarkDefaultId">The default theme identity for a dark application theme, or <see langword="null"/>.</param>
	/// <param name="LightDefaultId">The default theme identity for a light application theme, or <see langword="null"/>.</param>
	public sealed record BundledThemes(IReadOnlyList<ScriptTheme> Themes, IReadOnlyList<ScriptThemeIssue> Issues, string? DarkDefaultId, string? LightDefaultId);

	/// <summary>
	/// The result of reading the user's folder.
	/// </summary>
	/// <param name="Themes">The themes ordered by origin and label.</param>
	/// <param name="Issues">The files that could not be used.</param>
	public sealed record UserThemes(IReadOnlyList<ScriptTheme> Themes, IReadOnlyList<ScriptThemeIssue> Issues);
}
