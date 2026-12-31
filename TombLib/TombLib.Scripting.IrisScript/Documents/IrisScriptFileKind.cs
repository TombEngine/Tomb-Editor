namespace TombLib.Scripting.IrisScript.Documents;

/// <summary>
/// Identifies the kind of an IrisScript file.
/// </summary>
public enum IrisScriptFileKind
{
	/// <summary>
	/// An unrecognized file kind.
	/// </summary>
	Unknown,

	/// <summary>
	/// A script file.
	/// </summary>
	Script,

	/// <summary>
	/// A strings file.
	/// </summary>
	Strings
}
