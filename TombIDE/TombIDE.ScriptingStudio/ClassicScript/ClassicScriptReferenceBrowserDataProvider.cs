#nullable enable

using System.Data;
using TombLib.Scripting.ClassicScript.ReferenceTables;

namespace TombIDE.ScriptingStudio.ClassicScript;

internal sealed class ClassicScriptReferenceBrowserDataProvider
{
	private readonly ClassicScriptReferenceTableService _referenceTableService = new();

	// Every category is a table of the Script Catalog of the language service, named as the category.
	public DataTable GetTable(ReferenceItemType itemType)
		=> _referenceTableService.GetTable(itemType.ToString());
}
