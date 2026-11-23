using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Nickelony.CodeKit.Themes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace TombLib.Scripting.Wpf.Theming;

/// <summary>
/// Reads the themes of the bundled folder (listed in its <c>themes.json</c>) into catalog entries. A file that cannot be read becomes an issue
/// with its place of fault and is skipped; nothing here throws for a bad file.
/// </summary>
public static class ScriptThemeLoader
{
	/// <summary>
	/// The name of the manifest of the bundled folder.
	/// </summary>
	public const string ManifestFileName = "themes.json";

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

	private static ColorTheme? TryRead(ColorThemeReader reader, string path, ColorThemeKind? kind, List<ScriptThemeIssue> issues, ILogger logger)
	{
		ColorThemeReadResult result = reader.ReadFile(path, kind);

		if (result.Succeeded)
			return result.Theme;

		ColorThemeIssue fault = result.Issue!;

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

	/// <summary>
	/// The result of reading the bundled folder.
	/// </summary>
	/// <param name="Themes">The themes in the order of the manifest.</param>
	/// <param name="Issues">The entries that could not be used.</param>
	/// <param name="DarkDefaultId">The default theme identity for a dark application theme, or <see langword="null"/>.</param>
	/// <param name="LightDefaultId">The default theme identity for a light application theme, or <see langword="null"/>.</param>
	public sealed record BundledThemes(IReadOnlyList<ScriptTheme> Themes, IReadOnlyList<ScriptThemeIssue> Issues, string? DarkDefaultId, string? LightDefaultId);
}
