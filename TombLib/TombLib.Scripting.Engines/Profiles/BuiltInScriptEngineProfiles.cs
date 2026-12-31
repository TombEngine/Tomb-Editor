using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TombLib.Scripting.Profiles;

namespace TombLib.Scripting.Engines.Profiles;

/// <summary>
/// The engine profiles that ship with the application, one JSON file per engine, embedded in this assembly.
/// </summary>
/// <remarks>
/// The files are the data of the engines: <c>tr4</c>, <c>trng</c>, <c>trngce</c>, <c>tr2</c>, <c>tr3</c>, <c>trx</c> and <c>ten</c>. A later engine package
/// brings its profile as a file of its own instead of a change to this assembly.
/// </remarks>
public static class BuiltInScriptEngineProfiles
{
	private const string ResourcePrefix = "Profiles/";
	private const string ResourceSuffix = ".json";

	/// <summary>
	/// Gets the identifiers of the bundled profiles.
	/// </summary>
	public static IReadOnlyList<ScriptEngineProfileId> Ids { get; } = [.. GetResourceNames().Select(GetId)];

	/// <summary>
	/// Reads the bundled profile of an engine.
	/// </summary>
	/// <param name="id">The identifier of the engine profile.</param>
	/// <param name="reader">The reader that validates the profile.</param>
	/// <returns>The profile, or the issues of its file; an identifier without a bundled file is one issue.</returns>
	public static ScriptEngineProfileReadResult Read(ScriptEngineProfileId id, ScriptEngineProfileReader reader)
	{
		string resourceName = ResourcePrefix + id.Value + ResourceSuffix;

		using Stream? stream = typeof(BuiltInScriptEngineProfiles).Assembly.GetManifestResourceStream(resourceName);

		if (stream is null)
			return ScriptEngineProfileReadResult.Failure([new("(file)", $"There is no bundled profile '{id}'.")]);

		using var textReader = new StreamReader(stream);

		return reader.Read(textReader.ReadToEnd());
	}

	/// <summary>
	/// Reads every bundled profile.
	/// </summary>
	/// <param name="reader">The reader that validates the profiles.</param>
	/// <returns>The result of each profile, by identifier, in the order of <see cref="Ids"/>.</returns>
	public static IReadOnlyDictionary<ScriptEngineProfileId, ScriptEngineProfileReadResult> ReadAll(ScriptEngineProfileReader reader)
		=> Ids.ToDictionary(id => id, id => Read(id, reader));

	private static IEnumerable<string> GetResourceNames()
	{
		return Assembly.GetExecutingAssembly()
			.GetManifestResourceNames()
			.Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal) && name.EndsWith(ResourceSuffix, StringComparison.Ordinal))
			.Order(StringComparer.Ordinal);
	}

	private static ScriptEngineProfileId GetId(string resourceName)
		=> new(resourceName[ResourcePrefix.Length..^ResourceSuffix.Length]);
}
