using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;

namespace TombLib.Extensions.Wpf;

/// <summary>
/// Tells the content of a panel about the place that it is made for.
/// </summary>
[Experimental(ExperimentalTypes.Panels)]
public sealed class PanelPlace
{
    /// <summary>
    /// Gets the token that is cancelled when the content is thrown away: at the end of the program, or when it has failed. Timers and handlers of events end with it. Content that is <see cref="IDisposable"/> is disposed
    /// then too.
    /// </summary>
    public CancellationToken CancellationToken { get; init; }
}
