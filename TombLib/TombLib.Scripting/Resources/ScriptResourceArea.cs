namespace TombLib.Scripting.Resources;

/// <summary>
/// Names a content folder that ships next to the application.
/// </summary>
public enum ScriptResourceArea
{
	/// <summary>
	/// The <c>Resources</c> folder: per-language reference data, descriptions and manuals.
	/// </summary>
	Resources,

	/// <summary>
	/// The <c>Configs</c> folder: editor configuration, color schemes and grammars.
	/// </summary>
	Configs,

	/// <summary>
	/// The <c>TIDE</c> folder: bundled tools (compilers, language servers), project templates and engine install data.
	/// </summary>
	Tide
}
