using System.Diagnostics.CodeAnalysis;

namespace TombLib.Extensions.Wpf;

/// <summary>
/// The diagnostic of the types of this library, which can still change with a newer minor version of it (<see cref="ExperimentalAttribute"/>). An extension that uses such types turns the diagnostic off, and must be
/// built again when they have changed.
/// </summary>
internal static class ExperimentalTypes
{
    /// <summary>The panels and windows of extensions.</summary>
    public const string Panels = "TESUITE005";
}
