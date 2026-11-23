using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.Input;

namespace TombLib.Workbench.Wpf.DependencyInjection;

/// <summary>
/// Registers the WPF half of the workbench (T2, T38).
/// </summary>
public static class WorkbenchWpfServiceCollectionExtensions
{
    /// <summary>
    /// Registers the services that the WPF half supplies to the neutral workbench: the editor focus probe.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// The composition root awaits <see cref="WorkbenchKeyBindingsFactory.GetAsync"/> and hands the result to a
    /// <see cref="WorkbenchKeyRouter"/>, which it attaches to the window and to the floating windows of the dock.
    /// </remarks>
    public static IServiceCollection AddWorkbenchWpf(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IEditorFocusProbe, EditorKeyScope>();

        return services;
    }
}
