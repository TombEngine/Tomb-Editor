using TombLib.Scripting.Building;
using TombLib.Scripting.Languages;
using TombLib.Scripting.Profiles;

namespace TombLib.Scripting.IrisScript;

/// <summary>
/// The identifiers that engine profiles use to refer to IrisScript, its builders and its catalog source.
/// </summary>
public static class IrisScriptIds
{
	/// <summary>
	/// The identifier of the IrisScript language.
	/// </summary>
	public static readonly ScriptLanguageId Language = new("irisScript");

	/// <summary>
	/// The default TRNG builder, which compiles in process with IrisScript.
	/// </summary>
	public static readonly ScriptBuilderId NgScripterBuilder = new("ngScripter");

	/// <summary>
	/// The NG Center builder for TRNG, which runs NG Center (<c>NGC.exe</c>) through its virtual game engine folder.
	/// </summary>
	public static readonly ScriptBuilderId NgCenterBuilder = new("ngCenter");

	/// <summary>
	/// The TR4 builder, which compiles in process with the TR4 dialect of IrisScript.
	/// </summary>
	public static readonly ScriptBuilderId Tr4ScriptBuilder = new("tr4Script");

	/// <summary>
	/// The Script Catalog source over the reference catalog of the IrisScript language service.
	/// </summary>
	public static readonly CatalogSourceId NgReferenceCatalogSourceId = new("ngReference");
}
