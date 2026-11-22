namespace TombLib.Scripting.ClassicScript.Features;

/// <summary>
/// Names a root group of the outline of a ClassicScript file.
/// </summary>
public enum ClassicScriptOutlineGroupKind
{
	/// <summary>
	/// The section headers, such as <c>[Options]</c>.
	/// </summary>
	Sections,

	/// <summary>
	/// The levels, each named by its <c>Name=</c> text.
	/// </summary>
	Levels,

	/// <summary>
	/// The <c>#INCLUDE</c> lines.
	/// </summary>
	Includes,

	/// <summary>
	/// The <c>#DEFINE</c> lines.
	/// </summary>
	Defines
}
