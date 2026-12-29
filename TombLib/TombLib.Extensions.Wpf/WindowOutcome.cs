using System.Diagnostics.CodeAnalysis;

namespace TombLib.Extensions.Wpf;

/// <summary>
/// What became of a window.
/// </summary>
/// <param name="Kind">How it ended.</param>
[Experimental(ExperimentalTypes.Panels)]
public sealed record WindowOutcome(OutcomeKind Kind) : Outcome(Kind);
