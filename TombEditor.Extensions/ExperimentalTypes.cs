using System.Diagnostics.CodeAnalysis;

namespace TombEditor.Extensions;

/// <summary>
/// The diagnostics of the types that can still change with a newer minor version of this library (<see cref="ExperimentalAttribute"/>). An extension that uses such types turns the diagnostic off, and
/// must be built again when they have changed.
/// </summary>
internal static class ExperimentalTypes
{
    /// <summary>The tools for the 3D view, and the view itself.</summary>
    public const string Tools = "TESUITE001";

    /// <summary>The marks in the views of the level.</summary>
    public const string Marks = "TESUITE002";

    /// <summary>The faces without collision that extensions add to sectors.</summary>
    public const string AddedFaces = "TESUITE003";

    /// <summary>The ways of enemies and of Lara.</summary>
    public const string Ways = "TESUITE004";
}
