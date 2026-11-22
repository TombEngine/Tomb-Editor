using TombLib.Scripting.Building;
using TombLib.Scripting.Languages;

namespace TombLib.Scripting.ClassicScript;

/// <summary>
/// The identifiers that engine profiles use to refer to ClassicScript and its builders.
/// </summary>
public static class ClassicScriptIds
{
	/// <summary>
	/// The identifier of the ClassicScript language.
	/// </summary>
	public static readonly ScriptLanguageId Language = new("classicScript");

	/// <summary>
	/// The default TRNG builder, which compiles in process with NG_Scripter.NET.
	/// </summary>
	public static readonly ScriptBuilderId NgScripterBuilder = new("ngScripter");

	/// <summary>
	/// The old TRNG builder, which runs NG Center (<c>NGC.exe</c>) through its virtual game engine folder.
	/// </summary>
	public static readonly ScriptBuilderId NgCenterBuilder = new("ngCenter");

	/// <summary>
	/// The TR4 builder, which runs the DOS script compiler in DOSBox.
	/// </summary>
	public static readonly ScriptBuilderId Tr4ScriptBuilder = new("tr4Script");
}
