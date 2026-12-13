using System.Collections.Generic;
using TombLib.Scripting.Catalogs;
using TombLib.Scripting.IrisScript;
using TombLib.Scripting.IrisScript.Catalogs;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;

namespace TombLib.Scripting.Engines.Profiles;

/// <summary>
/// The catalog sources by id (plan T18, T34): the ids a profile file may name, and the creation of the reader of a source.
/// </summary>
public static class ScriptCatalogSourceRegistry
{
	/// <summary>
	/// Gets the ids of the built-in catalog sources.
	/// </summary>
	public static IReadOnlyList<CatalogSourceId> BuiltInIds { get; } = [IrisScriptIds.NgReferenceCatalogSourceId];

	/// <summary>
	/// Creates the reader of a catalog source of a profile.
	/// </summary>
	/// <param name="source">The source, as the profile names it.</param>
	/// <param name="binding">The language binding the source belongs to (<see cref="CatalogSource.Language"/>), or <see langword="null"/> when the profile names none.</param>
	/// <param name="irisScriptLabels">The texts of the IrisScript catalogs, or <see langword="null"/> for the English defaults.</param>
	/// <returns>The reader, or <see langword="null"/> when the source is not a built-in one or needs a binding that is missing.</returns>
	public static IScriptCatalogSource? Create(CatalogSource source, LanguageBindingContext? binding, IrisScriptLabels? irisScriptLabels = null)
	{
		if (source.SourceId == IrisScriptIds.NgReferenceCatalogSourceId && binding is not null)
			return NgReferenceCatalogSource.Create(binding, irisScriptLabels);

		return null;
	}
}
