using TombLib.Scripting;

namespace TombIDE.ScriptingStudio.Features.ScriptCatalog;

/// <summary>
/// Tells whether the language of the project has a Script Catalog: its engine profile names a catalog source.
/// </summary>
/// <remarks>
/// The capability belongs to the language, not to a list in the studio: a language module that gains catalogs gets the pane, and one that has none (Lua, TRX, the
/// game flow script) never shows it; the Outline takes its place in the layout (<c>CatalogSlotLayout</c>).
/// </remarks>
/// <param name="workspace">The workspace, whose profile names the catalog sources.</param>
internal sealed class ScriptCatalogCapability(ScriptWorkspace workspace)
{
	/// <summary>
	/// Gets a value indicating whether the language of the project has a catalog.
	/// </summary>
	public bool IsAvailable => workspace.Profile.Catalogs.Count > 0;
}
