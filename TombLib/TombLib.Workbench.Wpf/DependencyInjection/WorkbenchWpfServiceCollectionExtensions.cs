using System;
using System.Windows;
using System.Windows.Media;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.AsyncCoordination.Wpf;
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
    /// Registers the services that the WPF half supplies to the neutral workbench: the UI dispatcher, the editor focus probe, the icon
    /// factory, the message box service (its <see cref="WorkbenchMessageBoxServiceOptions"/>, when one is registered, give the owner and
    /// the labels) and the approval question of the agent bridge.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="resolveIcon">
    /// Turns an icon key into an image before the built-in rules run, for the studio's own resources, or <see langword="null"/>.
    /// </param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// <para>
    /// The <see cref="IUiDispatcher"/> is registered with <c>TryAdd</c> over the dispatcher of <see cref="Application"/>, so the
    /// command host, the key bindings and the surfaces marshal to the UI thread without the composition root passing one, and a root
    /// that registered its own first (<c>AddScriptingStudioNext</c> captures the dispatcher of the thread that composes) keeps it.
    /// </para>
    /// <para>
    /// The composition root awaits <see cref="WorkbenchKeyBindingsFactory.GetAsync"/> and hands the result to a
    /// <see cref="WorkbenchKeyRouter"/>, which it attaches to the window and to the floating windows of the dock, and to a
    /// <c>WorkbenchSurface</c>, whose <see cref="WorkbenchSurfaceEmitter"/> writes the menus and toolbars.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddWorkbenchWpf(this IServiceCollection services, Func<string, ImageSource?>? resolveIcon = null)
    {
        services.TryAddSingleton<IUiDispatcher>(static _ => CreateDispatcher());
        services.TryAddSingleton<IEditorFocusProbe, EditorKeyScope>();
        services.TryAddSingleton(provider => new WorkbenchIconFactory(resolveIcon, provider.GetService<ILogger<WorkbenchIconFactory>>()));
        services.TryAddSingleton(provider => new WorkbenchMessageBoxService(provider.GetService<WorkbenchMessageBoxServiceOptions>()));
        services.TryAddSingleton<IMessageBoxService>(provider => provider.GetRequiredService<WorkbenchMessageBoxService>());
        services.TryAddSingleton(provider => new AgentApprovalPrompt(provider.GetRequiredService<IMessageBoxService>(), provider.GetService<AgentApprovalTexts>()));
        services.TryAddSingleton<IAgentApprovalPrompt>(provider => provider.GetRequiredService<AgentApprovalPrompt>());

        return services;
    }

    // The dispatcher of the application, not of the thread that resolves the service: a scope can resolve on any thread.
    private static IUiDispatcher CreateDispatcher()
        => Application.Current is { } application ? UiDispatcher.From(application.Dispatcher) : UiDispatcher.FromCurrent();
}
