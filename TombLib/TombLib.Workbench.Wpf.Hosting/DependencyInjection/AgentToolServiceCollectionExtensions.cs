using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Wpf.AgentBridge;
using TombLib.WPF.Services;

namespace TombLib.Workbench.Wpf.DependencyInjection;

/// <summary>
/// Registers what every tool with an agent bridge has around it.
/// </summary>
public static class AgentToolServiceCollectionExtensions
{
    /// <summary>
    /// Registers the controller that runs the agent bridge as the agent settings of the suite say (<see cref="AgentToolController"/>), and the models of its switch in the menu
    /// (<see cref="AgentSwitchViewModel"/>) and of its status in the status bar (<see cref="AgentStatusViewModel"/>, which <see cref="AgentStatusIndicator"/> shows).
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="lifetime">The lifetime of the three: that of the program, or that of a scope for a host that serves a bridge in each scope.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// The tool registers its <see cref="AgentBridgeHost"/>, <see cref="SuiteAgentSettingsStore"/> and <see cref="AgentToolSwitch"/> itself. Nothing starts until the tool starts the controller.
    /// </remarks>
    public static IServiceCollection AddAgentToolController(this IServiceCollection services, ServiceLifetime lifetime = ServiceLifetime.Singleton)
    {
        services.AddSingleton<AgentBridgeUserRequest>();
        services.Add(new ServiceDescriptor(typeof(AgentToolController), typeof(AgentToolController), lifetime));

        // The two models keep a localization service of their own: keying it to a model changes the instance.
        services.Add(new ServiceDescriptor(
            typeof(AgentSwitchViewModel),
            static provider => new AgentSwitchViewModel(
                provider.GetRequiredService<AgentToolController>(),
                provider.GetRequiredService<AgentBridgeUserRequest>(),
                provider.GetRequiredService<IMessageBoxService>(),
                new LocalizationService(),
                provider.GetRequiredService<IUiDispatcher>()),
            lifetime));
        services.Add(new ServiceDescriptor(
            typeof(AgentStatusViewModel),
            static provider => new AgentStatusViewModel(
                provider.GetRequiredService<AgentToolController>(),
                new LocalizationService(),
                provider.GetRequiredService<IUiDispatcher>()),
            lifetime));

        return services;
    }
}
