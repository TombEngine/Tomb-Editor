using System;
using TombLib.WPF.Services;

namespace WadTool.Tests.Infrastructure;

/// <summary>Gives the shared dialogs, which find their services themselves, the container of a test, and takes it back so that a later test never finds a disposed one.</summary>
internal sealed class LocatedServices : IDisposable
{
    private readonly IServiceProvider? _previous = ServiceLocator.Current;

    /// <summary>Sets the container.</summary>
    /// <param name="services">The container of the test.</param>
    public LocatedServices(IServiceProvider services) => ServiceLocator.Configure(services);

    /// <inheritdoc/>
    public void Dispose()
        => typeof(ServiceLocator).GetProperty(nameof(ServiceLocator.Current))?.SetValue(null, _previous); // Configure takes no null.
}
