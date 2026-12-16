using System.Collections.Generic;
using TombLib.Scripting.Building;

namespace TombLib.Scripting.Profiles;

/// <summary>
/// Names a builder that an engine runs and the files whose save triggers it.
/// </summary>
/// <param name="BuilderId">The identifier of the builder, for example <c>ngScripter</c>, <c>tr4Script</c> or <c>gameFlow3</c>.</param>
/// <param name="Triggers">Globs, relative to the script folder, of the files whose save runs the builder when it builds on save.</param>
public sealed record BuilderBinding(ScriptBuilderId BuilderId, IReadOnlyList<string> Triggers);
