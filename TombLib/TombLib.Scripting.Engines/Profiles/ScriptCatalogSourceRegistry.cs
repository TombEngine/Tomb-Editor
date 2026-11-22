using System.Collections.Generic;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.Profiles;

namespace TombLib.Scripting.Engines.Profiles;

/// <summary>
/// The Script Catalog sources that ship with the application, which an engine profile may name.
/// </summary>
/// <remarks>
/// A source of ClassicScript (<see cref="ClassicScriptIds.NgReferenceCatalogSourceId"/>) is created from its language binding with
/// <c>NgReferenceCatalogSource.Create</c>, because it reads the options and the folders of that binding.
/// </remarks>
public static class ScriptCatalogSourceRegistry
{
	/// <summary>
	/// Gets the identifiers of the built-in catalog sources.
	/// </summary>
	public static IReadOnlyList<CatalogSourceId> BuiltInIds { get; } = [ClassicScriptIds.NgReferenceCatalogSourceId];
}
