using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using TombLib.Scripting.Engines.Profiles;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// Reads the project-level override of the language bindings (plan T17, T46): the <c>engine.bindings</c> object of <c>&lt;project root&gt;\.tide\settings.json</c>,
/// which adds bindings to the engine profile and removes others, for experiments.
/// </summary>
/// <remarks>
/// <para>
/// The file is the shareable settings file of the project, which the settings service also reads; <c>engine.bindings</c> is not a setting (it is
/// structure, read before any module exists), so the service keeps the key untouched when it writes. The shape:
/// </para>
/// <code>
/// { "engine.bindings": {
///     "remove": [ "lua", "classicScript:Scripts" ],
///     "add": [ { "language": "lua", "rootFolder": "Lua", "include": [ "**/*.lua" ], "exclude": [ ".API/**" ] } ] } }
/// </code>
/// <para>
/// A <c>remove</c> entry is a binding identity as <see cref="BindingKey"/> writes it (the language, and <c>:root</c> for a root other than the script
/// folder). An <c>add</c> entry has the fields of a language of a profile file and is validated the same way (the options go through
/// <see cref="IScriptLanguage.ParseOptions"/>); it goes after the bindings of the profile, so it never takes a file from them. A broken file or entry
/// is logged and ignored: the profile of the engine applies as it is. The old global "Enable Lua documents" setting is not migrated (T30).
/// </para>
/// </remarks>
internal static class ProjectBindingOverride
{
	/// <summary>
	/// The key of the override in the settings file.
	/// </summary>
	public const string Key = "engine.bindings";

	/// <summary>
	/// Applies the override of a project to an engine profile.
	/// </summary>
	/// <param name="profile">The profile of the engine.</param>
	/// <param name="settingsFile">The full path of <c>.tide\settings.json</c>; a missing file changes nothing.</param>
	/// <param name="reader">The profile reader that validates the added bindings.</param>
	/// <param name="logger">The logger of the issues, or <see langword="null"/> to log nothing.</param>
	/// <returns>The profile with the override applied, or <paramref name="profile"/> itself when there is nothing to apply.</returns>
	public static ScriptEngineProfile Apply(ScriptEngineProfile profile, string settingsFile, ScriptEngineProfileReader reader, ILogger? logger = null)
	{
		if (!File.Exists(settingsFile))
			return profile;

		try
		{
			using JsonDocument document = JsonDocument.Parse(
				File.ReadAllText(settingsFile),
				new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });

			if (document.RootElement.ValueKind != JsonValueKind.Object || !document.RootElement.TryGetProperty(Key, out JsonElement element))
				return profile;

			return ApplyElement(profile, element, reader, logger);
		}
		catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
		{
			logger?.LogWarning(exception, "The binding override in {File} could not be read; the engine profile '{Profile}' applies as it is.", settingsFile, profile.Id);

			return profile;
		}
	}

	private static ScriptEngineProfile ApplyElement(ScriptEngineProfile profile, JsonElement element, ScriptEngineProfileReader reader, ILogger? logger)
	{
		if (element.ValueKind != JsonValueKind.Object)
		{
			logger?.LogWarning("'{Key}' must be an object; the engine profile '{Profile}' applies as it is.", Key, profile.Id);

			return profile;
		}

		List<LanguageBinding> bindings = [.. profile.Languages];

		if (element.TryGetProperty("remove", out JsonElement remove))
			RemoveBindings(bindings, remove, logger);

		if (element.TryGetProperty("add", out JsonElement add))
			bindings.AddRange(ReadAdded(profile.Id, add, reader, logger));

		return bindings.SequenceEqual(profile.Languages) ? profile : profile with { Languages = bindings };
	}

	private static void RemoveBindings(List<LanguageBinding> bindings, JsonElement remove, ILogger? logger)
	{
		if (remove.ValueKind != JsonValueKind.Array)
		{
			logger?.LogWarning("'{Key}.remove' must be an array of binding names.", Key);

			return;
		}

		foreach (JsonElement entry in remove.EnumerateArray())
		{
			string? name = entry.ValueKind == JsonValueKind.String ? entry.GetString() : null;

			if (string.IsNullOrWhiteSpace(name))
			{
				logger?.LogWarning("An entry of '{Key}.remove' is not a binding name.", Key);

				continue;
			}

			int removed = bindings.RemoveAll(binding => string.Equals(binding.Key.ToString(), name.Trim(), StringComparison.OrdinalIgnoreCase));

			if (removed == 0)
				logger?.LogWarning("'{Key}.remove' names the binding '{Name}', which the profile does not have.", Key, name);
		}
	}

	private static IReadOnlyList<LanguageBinding> ReadAdded(ScriptEngineProfileId id, JsonElement add, ScriptEngineProfileReader reader, ILogger? logger)
	{
		if (add.ValueKind != JsonValueKind.Array)
		{
			logger?.LogWarning("'{Key}.add' must be an array of bindings.", Key);

			return [];
		}

		var added = new List<LanguageBinding>();

		foreach (JsonElement entry in add.EnumerateArray())
		{
			// An added binding is validated as a language of a profile file: a one-binding profile carries it through the reader.
			string json = $"{{ \"id\": \"{id.Value}\", \"languages\": [ {entry.GetRawText()} ] }}";
			ScriptEngineProfileReadResult result = reader.Read(json);

			if (result.Profile is { } single)
			{
				added.AddRange(single.Languages);

				continue;
			}

			foreach (ScriptEngineProfileIssue issue in result.Issues)
				logger?.LogWarning("A binding of '{Key}.add' is ignored: {Path}: {Message}", Key, issue.Path, issue.Message);
		}

		return added;
	}
}
