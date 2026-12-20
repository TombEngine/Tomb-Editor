using System;
using System.Collections.Generic;
using TombLib.Scripting.Building;

namespace TombIDE.ScriptingStudio.Hosting;

/// <summary>
/// How a build of the script that the host asked for ended.
/// </summary>
public enum ScriptBuildOutcome
{
	/// <summary>Every builder ran and none reported an error.</summary>
	Succeeded,

	/// <summary>A builder failed or reported an error.</summary>
	Failed,

	/// <summary>The engine of the project has no script build.</summary>
	NoBuilder,

	/// <summary>The build did not run to its end: a newer build took over, or the studio stopped.</summary>
	NotRun
}

/// <summary>
/// The end of a build of the script that the host asked for: the Build command of the studio, run for the host.
/// </summary>
/// <param name="Outcome">How the build ended.</param>
/// <param name="Problems">The problems that the builders reported, as the Problems list of the studio shows them.</param>
/// <param name="Duration">How long the builders ran.</param>
public sealed record ScriptBuildReport(ScriptBuildOutcome Outcome, IReadOnlyList<ScriptProblem> Problems, TimeSpan Duration);
