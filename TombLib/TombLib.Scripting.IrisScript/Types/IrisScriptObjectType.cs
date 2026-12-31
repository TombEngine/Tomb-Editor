namespace TombLib.Scripting.IrisScript.Types;

/// <summary>
/// Identifies the kind of an IrisScript object.
/// </summary>
public enum IrisScriptObjectType
{
	/// <summary>
	/// A section definition.
	/// </summary>
	Section,

	/// <summary>
	/// A level definition.
	/// </summary>
	Level,

	/// <summary>
	/// An include directive.
	/// </summary>
	Include,

	/// <summary>
	/// A define directive.
	/// </summary>
	Define
}
