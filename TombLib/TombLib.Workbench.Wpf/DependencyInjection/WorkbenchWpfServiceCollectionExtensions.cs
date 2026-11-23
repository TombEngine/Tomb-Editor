using System;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Keys;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.Workbench.Wpf.Dialogs;
using TombLib.Workbench.Wpf.Input;
using TombLib.Workbench.Wpf.Surfaces;

namespace TombLib.Workbench.Wpf.DependencyInjection;

/// <summary>
/// Registers the WPF half of the workbench (T2, T38).
/// </summary>
public static class WorkbenchWpfServiceCollectionExtensions
{
    /// <summary>
    /// Registers the services that the WPF half supplies to the neutral workbench: the editor focus probe, the icon factory and the
    /// message box service (its <see cref="MessageBoxServiceOptions"/>, when one is registered, give the owner and the labels) and the
    /// approval question of the agent bridge.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="resolveIcon">
    /// Turns an icon key into an image before the built-in rules run, for the studio's own resources, or <see langword="null"/>.
    /// </param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// <para>
    /// The composition root awaits <see cref="WorkbenchKeyBindingsFactory.GetAsync"/> and hands the result to a
    /// <see cref="WorkbenchKeyRouter"/>, which it attaches to the window and to the floating windows of the dock, and to a
    /// <c>WorkbenchSurface</c>, whose <see cref="WorkbenchSurfaceEmitter"/> writes the menus and toolbars.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddWorkbenchWpf(this IServiceCollection services, Func<string, ImageSource?>? resolveIcon = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IEditorFocusProbe, EditorKeyScope>();
        services.TryAddSingleton(new WorkbenchIconFactory(resolveIcon));
        services.TryAddSingleton(provider => new MessageBoxService(provider.GetService<MessageBoxServiceOptions>()));
        services.TryAddSingleton<IMessageBoxService>(provider => provider.GetRequiredService<MessageBoxService>());
        services.TryAddSingleton(provider => new AgentApprovalPrompt(provider.GetRequiredService<IMessageBoxService>(), provider.GetService<AgentApprovalTexts>()));
        services.TryAddSingleton<IAgentApprovalPrompt>(provider => provider.GetRequiredService<AgentApprovalPrompt>());

        return services;
    }
}
