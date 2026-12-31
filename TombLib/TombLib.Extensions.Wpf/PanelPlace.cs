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
    /// Gets the token that is cancelled when the content is thrown away: at the end of the program, when the project of <see cref="ProjectFolder"/> is closed, or when it has failed. Timers and handlers of events end with it. Content that is <see cref="IDisposable"/> is disposed
    /// then too.
    /// </summary>
    public CancellationToken CancellationToken { get; init; }

    /// <summary>
    /// Gets the folder of the project that the content is for, in TombIDE, which makes a content for each open project. In the other programs it is <see langword="null"/>. It is the <c>Folder</c> of a <c>GameProject</c>
    /// of <c>IOpenProjects</c>, whose id finds the scripts and the problems of the project.
    /// </summary>
    public string? ProjectFolder { get; init; }
}
