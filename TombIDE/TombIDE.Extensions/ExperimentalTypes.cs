using System.Diagnostics.CodeAnalysis;

namespace TombIDE.Extensions;

/// <summary>
/// The diagnostics of the types that can still change with a newer minor version of this library (<see cref="ExperimentalAttribute"/>). An extension that uses such types turns the diagnostic off, and
/// must be built again when they have changed.
/// </summary>
internal static class ExperimentalTypes
{
	/// <summary>The review and the check of script files, the visible lines of a script, the details of a project and of the state of its engine, what becomes of the script entries of its levels, the change of its plugins, and what makes a build of levels fail.</summary>
	public const string Projects = "TESUITE006";
}
