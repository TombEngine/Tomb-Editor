using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.KeyBindings;

namespace TombLib.Workbench.Keys;

/// <summary>
/// The optional settings of <see cref="WorkbenchKeyBindings"/>.
/// </summary>
public sealed record WorkbenchKeyBindingsOptions
{
    /// <summary>
    /// Gets the dispatcher of the UI thread, on which the service raises <see cref="WorkbenchKeyBindings.BindingsChanged"/>
    /// because the store completes its saves on a pool thread.
    /// </summary>
    public IUiDispatcher? Dispatcher { get; init; }

    /// <summary>Gets how a shortcut is written and read, or <see langword="null"/> for the profile of the platform.</summary>
    public KeyDisplayProfile? DisplayProfile { get; init; }

    /// <summary>Gets the logger that receives the diagnostics of the service, or <see langword="null"/> to drop them.</summary>
    public ILogger? Logger { get; init; }
}
