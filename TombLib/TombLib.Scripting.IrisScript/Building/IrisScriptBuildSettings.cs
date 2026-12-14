using System;
using TombLib.Scripting.IrisScript.Compilers;

namespace TombLib.Scripting.IrisScript.Building;

/// <summary>
/// The user settings that change how an IrisScript project builds.
/// </summary>
/// <param name="UseNgCenter">
/// Builds TRNG scripts with the old NG Center compiler instead of IrisScript. A temporary option of the first release; the
/// live diagnostics still come from IrisScript.
/// </param>
/// <param name="UseNewIncludeMethod">
/// Makes NG Center merge the <c>#INCLUDE</c> files before it compiles. It means nothing to IrisScript, which resolves
/// includes itself.
/// </param>
/// <param name="DescribeNgCenterSetupProblem">
/// Makes the sentence for an install that NG Center cannot work in (a folder with a character outside ASCII, a path that is too long, a missing or read-only settings file) in the language of
/// the host, or <see langword="null"/> for the English message of the exception.
/// </param>
public sealed record IrisScriptBuildSettings(bool UseNgCenter = false, bool UseNewIncludeMethod = false, Func<NgCenterSetupException, string>? DescribeNgCenterSetupProblem = null);
