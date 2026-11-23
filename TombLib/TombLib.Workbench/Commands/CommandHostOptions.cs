using System;
using Nickelony.Toolkit.AsyncCoordination.Threading;

namespace TombLib.Workbench.Commands;

/// <summary>
/// The settings of a <see cref="CommandHost"/>.
/// </summary>
public sealed record CommandHostOptions
{
    /// <summary>
    /// Gets the dispatcher of the UI thread, or <see langword="null"/> to run a command on the thread that starts it.
    /// </summary>
    /// <remarks>
    /// With a dispatcher, every handler starts on the UI thread whichever thread calls, so an agent bridge on a pool thread can
    /// run commands. The tracker of operations raises its changes there too.
    /// </remarks>
    public IUiDispatcher? Dispatcher { get; init; }

    /// <summary>
    /// Gets the callback that receives an exception the catalog, the runner or the tracker contained, such as a subscriber that
    /// threw, or <see langword="null"/> to drop them.
    /// </summary>
    public Action<Exception>? ReportFault { get; init; }
}
