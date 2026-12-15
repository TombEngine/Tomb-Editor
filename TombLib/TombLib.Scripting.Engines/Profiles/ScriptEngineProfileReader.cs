using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using TombLib.Scripting.Building;
using TombLib.Scripting.Engines.Building;
using TombLib.Scripting.Engines.Languages;
using TombLib.Scripting.Engines.Integration;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;

namespace TombLib.Scripting.Engines.Profiles;

/// <summary>
/// Reads an engine profile from JSON (one file per engine) and checks it against the languages and builders it names.
/// </summary>
/// <remarks>
/// <para>
/// The reader never throws for the content of a file: a malformed file, an unknown property, an unknown language or builder, a binding
/// root that is rooted or leaves the script folder, options that the language rejects and a duplicate binding are all issues in the result.
/// Every semantic problem of a file is reported together; a syntax or type error ends the read with that one issue.
/// </para>
/// <para>
/// The integration identifier is not checked against a registry yet: its registry arrives with the engine integrations. A catalog source
/// is checked against the sources the reader was given.
/// </para>
/// </remarks>
public sealed class ScriptEngineProfileReader
{
	private static readonly JsonSerializerOptions s_serializerOptions = new()
	{
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
		ReadCommentHandling = JsonCommentHandling.Skip,
		AllowTrailingCommas = true,
		Converters = { new ScriptIdJsonConverterFactory() }
	};

	private readonly Dictionary<ScriptLanguageId, IScriptLanguage> _languages;
	private readonly HashSet<ScriptBuilderId> _builders;
	private readonly HashSet<CatalogSourceId> _catalogSources;
	private readonly HashSet<ScriptIntegrationId> _integrations;

	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptEngineProfileReader"/> class.
	/// </summary>
	/// <param name="languages">The languages a profile may bind; they also validate the options of a binding.</param>
	/// <param name="builders">The builders a profile may name.</param>
	/// <param name="catalogSources">
	/// The catalog sources a profile may name, or <see langword="null"/> for the built-in ones (<see cref="ScriptCatalogSourceRegistry.BuiltInIds"/>), so
	/// the bundled profiles read; pass an empty list for none.
	/// </param>
	/// <param name="integrations">The engine script integrations a profile may name, or <see langword="null"/> for the built-in ones.</param>
	public ScriptEngineProfileReader(IEnumerable<IScriptLanguage> languages, IEnumerable<ScriptBuilderId> builders, IEnumerable<CatalogSourceId>? catalogSources = null, IEnumerable<ScriptIntegrationId>? integrations = null)
	{
		_languages = languages.ToDictionary(language => language.Id);
		_builders = [.. builders];
		_catalogSources = [.. catalogSources ?? ScriptCatalogSourceRegistry.BuiltInIds];
		_integrations = [.. integrations ?? ScriptIntegrationRegistry.BuiltInIds];
	}

	/// <summary>
	/// Creates a reader for the built-in languages, builders and catalog sources.
	/// </summary>
	/// <returns>The reader.</returns>
	public static ScriptEngineProfileReader CreateDefault()
		=> new(BuiltInScriptLanguages.Create(), ScriptBuilderRegistry.BuiltInIds, ScriptCatalogSourceRegistry.BuiltInIds, ScriptIntegrationRegistry.BuiltInIds);

	/// <summary>
	/// Reads a profile from JSON text.
	/// </summary>
	/// <param name="json">The text of a profile file.</param>
	/// <returns>The profile, or the issues of the file.</returns>
	public ScriptEngineProfileReadResult Read(string json)
	{
		ProfileFile? file;

		try
		{
			file = JsonSerializer.Deserialize<ProfileFile>(json, s_serializerOptions);
		}
		catch (JsonException exception)
		{
			return ScriptEngineProfileReadResult.Failure([new(GetPath(exception), exception.Message)]);
		}

		return file is null
			? ScriptEngineProfileReadResult.Failure([new("(file)", "The profile must be a JSON object.")])
			: Validate(file);
	}

	/// <summary>
	/// Reads a profile from a file.
	/// </summary>
	/// <param name="path">The path of a profile file.</param>
	/// <returns>The profile, or the issues of the file; a file that cannot be read is one issue.</returns>
	public ScriptEngineProfileReadResult ReadFile(string path)
	{
		try
		{
			return Read(File.ReadAllText(path));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			return ScriptEngineProfileReadResult.Failure([new("(file)", $"The file cannot be read: {exception.Message}")]);
		}
	}

	private static string GetPath(JsonException exception)
		=> string.IsNullOrEmpty(exception.Path) || exception.Path == "$" ? "(file)" : exception.Path.TrimStart('$', '.');

	private ScriptEngineProfileReadResult Validate(ProfileFile file)
	{
		var issues = new List<ScriptEngineProfileIssue>();

		if (file.Id is null)
			issues.Add(new("id", "The profile needs an id."));

		List<LanguageBinding> languages = ValidateLanguages(file.Languages, issues);
		List<BuilderBinding> builders = ValidateBuilders(file.Builders, issues);
		List<string> requiredFiles = ValidateRequiredFiles(file.RequiredFiles, issues);
		List<CatalogSource> catalogs = ValidateCatalogs(file.Catalogs, issues);

		if (file.Integration is not null && !_integrations.Contains(file.Integration))
			issues.Add(new("integration", $"There is no script integration '{file.Integration}'."));

		if (issues.Count > 0 || file.Id is null)
			return ScriptEngineProfileReadResult.Failure(issues);

		return ScriptEngineProfileReadResult.Success(new ScriptEngineProfile(file.Id, languages, builders, requiredFiles, catalogs, file.Integration));
	}

	private List<LanguageBinding> ValidateLanguages(List<LanguageFile>? files, List<ScriptEngineProfileIssue> issues)
	{
		var bindings = new List<LanguageBinding>();
		var keys = new Dictionary<BindingKey, int>();

		if (files is null || files.Count == 0)
		{
			issues.Add(new("languages", "The profile needs at least one language binding."));
			return bindings;
		}

		for (int i = 0; i < files.Count; i++)
		{
			string path = $"languages[{i}]";
			LanguageFile file = files[i];
			int issueCount = issues.Count;

			if (file.Language is null)
				issues.Add(new($"{path}.language", "The binding needs a language."));
			else if (!_languages.ContainsKey(file.Language))
				issues.Add(new($"{path}.language", $"Unknown language '{file.Language}'. Known languages: {string.Join(", ", _languages.Keys)}."));

			string rootFolder = file.RootFolder ?? ".";

			if (!TryNormalizeRoot(rootFolder, path, issues))
				rootFolder = ".";

			CheckGlobs(file.Include, $"{path}.include", requireOne: true, issues);
			CheckGlobs(file.Exclude, $"{path}.exclude", requireOne: false, issues);

			if (file.Language is not null && _languages.TryGetValue(file.Language, out IScriptLanguage? language))
				CheckOptions(language, file.Options, $"{path}.options", issues);

			if (issues.Count != issueCount || file.Language is null)
				continue;

			var binding = new LanguageBinding(file.Language, rootFolder, file.Include ?? [], file.Exclude ?? [], file.Options);

			if (keys.TryGetValue(binding.Key, out int first))
				issues.Add(new(path, $"The language and root folder are already bound by languages[{first}]."));
			else
				keys.Add(binding.Key, i);

			bindings.Add(binding);
		}

		return bindings;
	}

	private static bool TryNormalizeRoot(string rootFolder, string path, List<ScriptEngineProfileIssue> issues)
	{
		try
		{
			_ = BindingRoot.Normalize(rootFolder);

			return true;
		}
		catch (ArgumentException)
		{
			issues.Add(new($"{path}.rootFolder", $"The root folder '{rootFolder}' must be relative to the script folder and stay below it (no rooted path, no '..')."));

			return false;
		}
	}

	private static void CheckGlobs(List<string>? globs, string path, bool requireOne, List<ScriptEngineProfileIssue> issues)
	{
		if (globs is null || globs.Count == 0)
		{
			if (requireOne)
				issues.Add(new(path, "The binding needs at least one include glob."));

			return;
		}

		for (int i = 0; i < globs.Count; i++)
		{
			if (string.IsNullOrWhiteSpace(globs[i]))
				issues.Add(new($"{path}[{i}]", "A glob must not be empty."));
		}
	}

	private static void CheckOptions(IScriptLanguage language, JsonElement? options, string path, List<ScriptEngineProfileIssue> issues)
	{
		ScriptLanguageOptionsResult result = language.ParseOptions(options);

		foreach (ScriptLanguageOptionsIssue issue in result.Issues)
			issues.Add(new(issue.OptionName == "(root)" ? path : $"{path}.{issue.OptionName}", issue.Message));
	}

	private List<BuilderBinding> ValidateBuilders(List<BuilderFile>? files, List<ScriptEngineProfileIssue> issues)
	{
		var builders = new List<BuilderBinding>();
		var seen = new HashSet<ScriptBuilderId>();

		for (int i = 0; files is not null && i < files.Count; i++)
		{
			string path = $"builders[{i}]";
			BuilderFile file = files[i];

			if (file.Builder is null)
			{
				issues.Add(new($"{path}.builder", "The binding needs a builder."));
				continue;
			}

			if (!_builders.Contains(file.Builder))
				issues.Add(new($"{path}.builder", $"Unknown builder '{file.Builder}'. Known builders: {string.Join(", ", _builders)}."));
			else if (!seen.Add(file.Builder))
				issues.Add(new($"{path}.builder", $"The builder '{file.Builder}' is listed twice."));

			CheckGlobs(file.Triggers, $"{path}.triggers", requireOne: false, issues);
			builders.Add(new BuilderBinding(file.Builder, file.Triggers ?? []));
		}

		return builders;
	}

	private static List<string> ValidateRequiredFiles(List<string>? files, List<ScriptEngineProfileIssue> issues)
	{
		for (int i = 0; files is not null && i < files.Count; i++)
		{
			string file = files[i];
			string[] segments = file.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);

			if (string.IsNullOrWhiteSpace(file) || Path.IsPathRooted(file) || file.StartsWith('/') || file.StartsWith('\\') || segments.Contains(".."))
				issues.Add(new($"requiredFiles[{i}]", $"The required file '{file}' must be a path below the script folder (no rooted path, no '..')."));
		}

		return files ?? [];
	}

	private List<CatalogSource> ValidateCatalogs(List<CatalogFile>? files, List<ScriptEngineProfileIssue> issues)
	{
		var catalogs = new List<CatalogSource>();

		for (int i = 0; files is not null && i < files.Count; i++)
		{
			string path = $"catalogs[{i}]";
			CatalogFile file = files[i];

			if (file.Source is null)
			{
				issues.Add(new($"{path}.source", "The catalog needs a source."));
				continue;
			}

			if (!_catalogSources.Contains(file.Source))
				issues.Add(new($"{path}.source", $"Unknown catalog source '{file.Source}'."));

			if (file.Language is not null && !_languages.ContainsKey(file.Language))
				issues.Add(new($"{path}.language", $"Unknown language '{file.Language}'."));

			catalogs.Add(new CatalogSource(file.Source, file.Language, file.Options));
		}

		return catalogs;
	}

	private sealed class ProfileFile
	{
		[JsonPropertyName("$schema")]
		public string? Schema { get; set; }

		public ScriptEngineProfileId? Id { get; set; }

		public List<LanguageFile>? Languages { get; set; }

		public List<BuilderFile>? Builders { get; set; }

		public List<string>? RequiredFiles { get; set; }

		public List<CatalogFile>? Catalogs { get; set; }

		public ScriptIntegrationId? Integration { get; set; }
	}

	private sealed class LanguageFile
	{
		public ScriptLanguageId? Language { get; set; }

		public string? RootFolder { get; set; }

		public List<string>? Include { get; set; }

		public List<string>? Exclude { get; set; }

		public JsonElement? Options { get; set; }
	}

	private sealed class BuilderFile
	{
		public ScriptBuilderId? Builder { get; set; }

		public List<string>? Triggers { get; set; }
	}

	private sealed class CatalogFile
	{
		public CatalogSourceId? Source { get; set; }

		public ScriptLanguageId? Language { get; set; }

		public JsonElement? Options { get; set; }
	}
}
