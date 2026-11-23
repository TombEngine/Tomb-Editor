namespace TombIDE.ScriptingStudio.Languages.ClassicScript;

/// <summary>
/// The ids of the commands of the ClassicScript module (plan T4: <c>area.action</c>).
/// </summary>
public static class ClassicScriptCommandIds
{
	/// <summary>
	/// Types the first free index of the command on the caret line ("Type First Available ID").
	/// </summary>
	public const string TypeFirstAvailableId = "classicScript.typeFirstAvailableId";

	/// <summary>
	/// Creates a script file and writes an <c>#INCLUDE</c> line for it at the caret ("New File at Caret Position").
	/// </summary>
	public const string NewInclude = "classicScript.newInclude";

	/// <summary>
	/// Opens the TRNG script reference manual.
	/// </summary>
	public const string OpenManual = "classicScript.openManual";
}
