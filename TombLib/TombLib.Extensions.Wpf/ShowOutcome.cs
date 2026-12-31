using System.Diagnostics.CodeAnalysis;

namespace TombLib.Extensions.Wpf;

/// <summary>
/// What became of showing or hiding a panel, or of a window.
/// </summary>
/// <param name="Kind">How it ended.</param>
[Experimental(ExperimentalTypes.Panels)]
public sealed record ShowOutcome(OutcomeKind Kind) : Outcome(Kind);
