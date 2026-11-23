using Microsoft.Extensions.Logging;
using System.Collections.Generic;
using TombLib.Scripting.Integration;
using TombLib.Scripting.Languages;

namespace TombLib.Scripting.Engines.Integration;

/// <summary>
/// The engine script integrations by id (plan T34): the ids that the profile files may name, and the creation of an integration for a workspace.
/// </summary>
public static class ScriptIntegrationRegistry
{
	/// <summary>
	/// The integration of TR4: ClassicScript level requests.
	/// </summary>
	public static readonly ScriptIntegrationId Tr4 = new("tr4");

	/// <summary>
	/// The integration of TR2: GameFlow level requests.
	/// </summary>
	public static readonly ScriptIntegrationId Tr2 = new("tr2");

	/// <summary>
	/// The integration of TR3: GameFlow level requests.
	/// </summary>
	public static readonly ScriptIntegrationId Tr3 = new("tr3");

	/// <summary>
	/// The integration of Tomb Engine: Lua level requests, with the Lua file of the level.
	/// </summary>
	public static readonly ScriptIntegrationId Ten = new("ten");

	/// <summary>
	/// The integration of TRNG: ClassicScript level requests plus the plugin entry and the NG string.
	/// </summary>
	public static readonly ScriptIntegrationId Trng = new("trng");

	/// <summary>
	/// The integration of the TRX engines: the level requests as positional inserts into <c>gameflow.json5</c>.
	/// </summary>
	public static readonly ScriptIntegrationId Trx = new("trx");

	/// <summary>
	/// Gets the ids of the built-in integrations.
	/// </summary>
	public static IReadOnlyList<ScriptIntegrationId> BuiltInIds { get; } = [Tr4, Trng, Trx, Tr2, Tr3, Ten];

	/// <summary>
	/// Creates the integration of an id for a workspace.
	/// </summary>
	/// <param name="id">The id, from <see cref="Profiles.ScriptEngineProfileReader"/> of the profile.</param>
	/// <param name="workspace">The workspace of the project.</param>
	/// <param name="snapshots">The current text of the project files, open or not.</param>
	/// <param name="loggers">The logger factory of the integrations that warn, or <see langword="null"/> to log nothing.</param>
	/// <returns>The integration, or <see langword="null"/> when the id is not a built-in one.</returns>
	public static IEngineScriptIntegration? Create(ScriptIntegrationId id, ScriptWorkspace workspace, IDocumentSnapshotSource snapshots, ILoggerFactory? loggers = null)
	{
		if (id == Tr4)
			return new ClassicScriptIntegration(workspace, snapshots);

		if (id == Tr2)
			return new GameFlowScriptIntegration(workspace, snapshots, @"pix\mansion.pcx");

		if (id == Tr3)
			return new GameFlowScriptIntegration(workspace, snapshots, @"pix\house.bmp");

		if (id == Ten)
			return new TenScriptIntegration(workspace, snapshots, loggers?.CreateLogger<TenScriptIntegration>());

		if (id == Trx)
			return new TrxScriptIntegration(workspace, snapshots, loggers?.CreateLogger<TrxScriptIntegration>());

		return id == Trng ? new TrngScriptIntegration(workspace, snapshots) : null;
	}
}
