using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData;
using TombLib.Scripting.Engines.Profiles;
using TombLib.Scripting.Profiles;

namespace TombIDE.ScriptingStudio.Composition;

/// <summary>
/// Maps the engine of a project to its engine profile (plan 2.7, T17, T34): the one place of the studio, with
/// <see cref="ScriptWorkspaceFactory"/>, that names <see cref="TRVersion.Game"/>.
/// </summary>
/// <remarks>
/// <para>
/// The profiles are the JSON files of <c>TombLib.Scripting.Engines</c>. No feature branches on the game version (T17): it asks the profile
/// of the workspace which languages are bound.
/// </para>
/// <para>
/// An engine without a profile gets the plain profile: no language bindings, so every file opens as plain text. Today that is only TR5, which
/// TombIDE has no scripts for. The project-level override of the bindings (<c>.tide\settings.json</c>, T46) joins the catalog with the
/// language modules.
/// </para>
/// </remarks>
internal sealed class ScriptEngineProfileCatalog
{
	/// <summary>
	/// The identifier of the profile that binds no language.
	/// </summary>
	public static readonly ScriptEngineProfileId PlainId = new("plain");

	private readonly IReadOnlyDictionary<ScriptEngineProfileId, ScriptEngineProfile> _profiles;

	/// <summary>
	/// Initializes a new instance of the <see cref="ScriptEngineProfileCatalog"/> class.
	/// </summary>
	/// <param name="profiles">The profiles by identifier; every identifier that <see cref="GetProfileId"/> can answer, except the plain one, must be in it.</param>
	public ScriptEngineProfileCatalog(IReadOnlyDictionary<ScriptEngineProfileId, ScriptEngineProfile> profiles)
	{
		ArgumentNullException.ThrowIfNull(profiles);

		_profiles = profiles;
	}

	/// <summary>
	/// Reads the bundled profiles of <c>TombLib.Scripting.Engines</c>.
	/// </summary>
	/// <returns>The catalog.</returns>
	/// <exception cref="InvalidOperationException">A bundled profile has issues, which is a defect of the application.</exception>
	public static ScriptEngineProfileCatalog CreateBundled()
	{
		IReadOnlyDictionary<ScriptEngineProfileId, ScriptEngineProfileReadResult> results = BuiltInScriptEngineProfiles.ReadAll(ScriptEngineProfileReader.CreateDefault());

		ScriptEngineProfileId[] failed = [.. results.Where(static pair => !pair.Value.Succeeded).Select(static pair => pair.Key)];

		if (failed.Length > 0)
		{
			string issues = string.Join("; ", failed.SelectMany(id => results[id].Issues.Select(issue => $"{id}: {issue}")));

			throw new InvalidOperationException("A bundled engine profile is invalid: " + issues);
		}

		return new ScriptEngineProfileCatalog(results.ToDictionary(static pair => pair.Key, static pair => pair.Value.Profile ?? throw new InvalidOperationException("The bundled engine profile " + pair.Key + " has no profile.")));
	}

	/// <summary>
	/// Gets the identifier of the profile of an engine.
	/// </summary>
	/// <param name="game">The engine of the project.</param>
	/// <returns>The profile identifier; <see cref="PlainId"/> for an engine without scripts.</returns>
	public static ScriptEngineProfileId GetProfileId(TRVersion.Game game)
	{
		return game switch
		{
			TRVersion.Game.TR2 => new("tr2"),
			TRVersion.Game.TR3 => new("tr3"),
			TRVersion.Game.TR4 => new("tr4"),
			TRVersion.Game.TRNG => new("trng"),
			TRVersion.Game.TombEngine => new("ten"),
			TRVersion.Game.TR1 or TRVersion.Game.TR1X or TRVersion.Game.TR2X or TRVersion.Game.TR3X => new("trx"),
			_ => PlainId
		};
	}

	/// <summary>
	/// Gets the profile of an engine.
	/// </summary>
	/// <param name="game">The engine of the project.</param>
	/// <returns>The profile; the plain profile for an engine without scripts.</returns>
	/// <exception cref="InvalidOperationException">The profile of the engine is not in the catalog.</exception>
	public ScriptEngineProfile GetProfile(TRVersion.Game game)
	{
		ScriptEngineProfileId id = GetProfileId(game);

		if (id == PlainId)
			return new ScriptEngineProfile(PlainId, [], [], [], [], null);

		return _profiles.TryGetValue(id, out ScriptEngineProfile? profile)
			? profile
			: throw new InvalidOperationException($"The catalog has no engine profile '{id}' for {game}.");
	}
}
