using System;
using System.Collections.Generic;

namespace TombLib.Scripting.Building;

/// <summary>
/// The outcome of one build.
/// </summary>
/// <param name="Succeeded">Whether the build produced its output.</param>
/// <param name="Problems">The problems found, with file, range, severity and message.</param>
/// <param name="Duration">How long the build took.</param>
public sealed record ScriptBuildResult(bool Succeeded, IReadOnlyList<ScriptProblem> Problems, TimeSpan Duration);
