namespace TombIDE.ScriptingStudio.Languages.IrisScript;

/// <summary>
/// The ids of the commands of the IrisScript module (plan T4: <c>area.action</c>).
/// </summary>
public static class IrisScriptCommandIds
{
	/// <summary>
	/// Types the first free index of the command on the caret line ("Type First Available ID").
	/// </summary>
	public const string TypeFirstAvailableId = "irisScript.typeFirstAvailableId";

	/// <summary>
	/// Creates a script file and writes an <c>#INCLUDE</c> line for it at the caret ("New File at Caret Position").
	/// </summary>
	public const string NewInclude = "irisScript.newInclude";

	/// <summary>
	/// Opens the TRNG script reference manual.
	/// </summary>
	public const string OpenManual = "irisScript.openManual";

	/// <summary>
	/// Opens the text editor of the language file whose string table is shown ("View Code").
	/// </summary>
	public const string ViewCode = "irisScript.viewCode";

	/// <summary>
	/// Opens the string table of the language file whose text is shown ("View as String Table").
	/// </summary>
	public const string OpenStringTable = "irisScript.openStringTable";
}
