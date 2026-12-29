using System;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// Tells that the script was built, whoever asked for it.
/// </summary>
/// <param name="report">How the build ended.</param>
/// <param name="isAfterSave">Whether it ran because a file was saved.</param>
public sealed class StudioScriptBuiltEventArgs(ScriptBuildReport report, bool isAfterSave) : EventArgs
{
	/// <summary>Gets how the build ended.</summary>
	public ScriptBuildReport Report { get; } = report;

	/// <summary>Gets a value indicating whether the build ran because a file was saved.</summary>
	public bool IsAfterSave { get; } = isAfterSave;
}
