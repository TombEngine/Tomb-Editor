namespace TombLib.Scripting.ClassicScript.Building;

/// <summary>
/// The user settings that change how a ClassicScript project builds.
/// </summary>
/// <param name="UseNgCenter">
/// Builds TRNG scripts with the old NG Center compiler instead of IrisScript. A temporary option of the first release; the
/// live diagnostics still come from IrisScript.
/// </param>
/// <param name="UseNewIncludeMethod">
/// Makes NG Center merge the <c>#INCLUDE</c> files before it compiles. It means nothing to IrisScript, which resolves
/// includes itself.
/// </param>
public sealed record ClassicScriptBuildSettings(bool UseNgCenter = false, bool UseNewIncludeMethod = false);
