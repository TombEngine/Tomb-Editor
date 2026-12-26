using System.Collections.Generic;
using TombLib.Scripting.Integration;

namespace TombLib.Scripting.Profiles;

/// <summary>
/// Describes what an engine needs from the scripting libraries: which languages it uses and where, how it builds,
/// which reference data it has, which files it requires and how its level scripts are edited.
/// </summary>
/// <remarks>
/// The profile knows nothing about game versions. Profiles are data (one JSON file per engine), so adding an engine
/// is a data file plus, when needed, a builder or an integration.
/// </remarks>
/// <param name="Id">The identifier of the engine profile, for example <c>tr4</c>, <c>trng</c>, <c>trx</c> or <c>ten</c>.</param>
/// <param name="Languages">The language bindings; the order is the precedence when matching a file to a language.</param>
/// <param name="Builders">The builders in build order.</param>
/// <param name="RequiredFiles">The files the engine needs, relative to the script folder, for example <c>Script.txt</c>.</param>
/// <param name="Catalogs">The sources of the Script Catalog data of the engine.</param>
/// <param name="IntegrationId">The identifier of the engine script integration, or <see langword="null"/> for none.</param>
public sealed record ScriptEngineProfile(
	ScriptEngineProfileId Id,
	IReadOnlyList<LanguageBinding> Languages,
	IReadOnlyList<BuilderBinding> Builders,
	IReadOnlyList<string> RequiredFiles,
	IReadOnlyList<CatalogSource> Catalogs,
	ScriptIntegrationId? IntegrationId);
