using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.Scripting.Engines.Profiles;
using TombLib.Scripting.Profiles;
using TombLib.Scripting.State;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// Gives the engine profile of a project (plan 2.7, T17, T34, step 8.1): the one place of the studio, with
/// <see cref="ScriptWorkspaceFactory"/>, that picks a profile. The studio names no engine: the host says which profile serves its engine (<see cref="TombIDE.ScriptingStudio.Hosting.IScriptingStudioProjectSource.ScriptProfileId"/>).
/// </summary>
/// <remarks>
/// <para>
/// The profiles are the JSON files of <c>TombLib.Scripting.Engines</c>. No feature branches on the game version (T17): it asks the profile
/// of the workspace which languages are bound.
/// </para>
/// <para>
/// An engine without a profile gets the plain profile: no language bindings, so every file opens as plain text. Today that is an engine whose host gives no profile, which
/// TombIDE has no scripts for. The project-level override of the bindings (<c>.tide\settings.json</c>, T46) is applied on top of the profile
/// (<see cref="ProjectBindingOverride"/>).
/// </para>
/// <para>
/// The catalog takes the profiles it serves, so a test can add a profile that ships nowhere (the IrisScript and Lua stand-in for the upcoming
/// engine, plan phase 6) and choose which engine maps to it; the application builds it from the bundled profiles only
/// (<see cref="CreateBundled"/>).
/// </para>
/// </remarks>
internal sealed class ScriptEngineProfileCatalog
{
	/// <summary>
	/// The identifier of the profile that binds no language.
	/// </summary>
	public static readonly ScriptEngineProfileId PlainId = new("plain");

	private readonly IReadOnlyDictionary<ScriptEngineProfileId, ScriptEngineProfile> _profiles;
	private readonly Func<string, ScriptEngineProfileId> _selectProfileId;
	private readonly ScriptEngineProfileReader _reader;
	private readonly ILogger? _logger;

	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptEngineProfileCatalog"/> class.
	/// </summary>
	/// <param name="profiles">The profiles by identifier; every identifier that the selector can answer, except the plain one, must be in it.</param>
	/// <param name="selectProfileId">Maps the profile identifier that a host asks for to the one that is served, or <see langword="null"/> for <see cref="GetProfileId"/> (the identifier itself).</param>
	/// <param name="reader">The reader that validates the bindings that a project adds, or <see langword="null"/> for the reader of the built-in languages.</param>
	/// <param name="logger">The logger of the issues of a project override, or <see langword="null"/> to log nothing.</param>
	public ScriptEngineProfileCatalog(
		IReadOnlyDictionary<ScriptEngineProfileId, ScriptEngineProfile> profiles,
		Func<string, ScriptEngineProfileId>? selectProfileId = null,
		ScriptEngineProfileReader? reader = null,
		ILogger? logger = null)
	{
		ArgumentNullException.ThrowIfNull(profiles);

		_profiles = profiles;
		_selectProfileId = selectProfileId ?? GetProfileId;
		_reader = reader ?? ScriptEngineProfileReader.CreateDefault();
		_logger = logger;
	}

	/// <summary>
	/// Reads the bundled profiles of <c>TombLib.Scripting.Engines</c>.
	/// </summary>
	/// <param name="logger">The logger of the issues of a project override, or <see langword="null"/> to log nothing.</param>
	/// <returns>The catalog.</returns>
	/// <exception cref="InvalidOperationException">A bundled profile has issues, which is a defect of the application.</exception>
	public static ScriptEngineProfileCatalog CreateBundled(ILogger? logger = null)
	{
		ScriptEngineProfileReader reader = ScriptEngineProfileReader.CreateDefault();
		IReadOnlyDictionary<ScriptEngineProfileId, ScriptEngineProfileReadResult> results = BuiltInScriptEngineProfiles.ReadAll(reader);

		ScriptEngineProfileId[] failed = [.. results.Where(static pair => !pair.Value.Succeeded).Select(static pair => pair.Key)];

		if (failed.Length > 0)
		{
			string issues = string.Join("; ", failed.SelectMany(id => results[id].Issues.Select(issue => $"{id}: {issue}")));

			throw new InvalidOperationException("A bundled engine profile is invalid: " + issues);
		}

		return new ScriptEngineProfileCatalog(results.ToDictionary(static pair => pair.Key, static pair => pair.Value.Profile ?? throw new InvalidOperationException("The bundled engine profile " + pair.Key + " has no profile.")), reader: reader, logger: logger);
	}

	/// <summary>
	/// Gets the identifier of the profile that a host asks for: the identifier itself, or the plain one when the host has none.
	/// </summary>
	/// <param name="profileId">The profile identifier that the host gave (<see cref="TombIDE.ScriptingStudio.Hosting.IScriptingStudioProjectSource.ScriptProfileId"/>).</param>
	/// <returns>The profile identifier; <see cref="PlainId"/> for an engine without scripts.</returns>
	public static ScriptEngineProfileId GetProfileId(string profileId)
		=> string.IsNullOrWhiteSpace(profileId) ? PlainId : new(profileId.Trim());

	/// <summary>
	/// Gets the profile that a host asked for.
	/// </summary>
	/// <param name="profileId">The identifier of the script profile of the engine of the project.</param>
	/// <param name="projectRoot">The project folder, whose <c>.tide\settings.json</c> may add or remove bindings, or <see langword="null"/> for the profile as it is.</param>
	/// <returns>The profile; the plain profile for an engine without scripts.</returns>
	/// <exception cref="InvalidOperationException">The profile is not in the catalog.</exception>
	public ScriptEngineProfile GetProfile(string profileId, string? projectRoot = null)
	{
		ScriptEngineProfileId id = _selectProfileId(profileId);

		if (id == PlainId)
			return new ScriptEngineProfile(PlainId, [], [], [], [], null);

		ScriptEngineProfile profile = _profiles.TryGetValue(id, out ScriptEngineProfile? found)
			? found
			: throw new InvalidOperationException($"The catalog has no engine profile '{id}'.");

		return projectRoot is null
			? profile
			: ProjectBindingOverride.Apply(profile, Path.Combine(ProjectStateFolder.GetPath(projectRoot), "settings.json"), _reader, _logger);
	}
}
