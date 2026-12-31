using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.Sessions;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// The state of a <see cref="Workspace"/> in a second container. A workspace that is made without a container has one of its own, which holds the state only, and the tests of the commands build the
/// container of the program over it: with the state shared, both hold the same services, the open level session among them, as in the program, where there is one container.
/// </summary>
internal static class WorkspaceStateSharing
{
    /// <summary>
    /// Registers the services that hold the state of a workspace, before the registrations of the program, which keep them. They are registered as instances, so they end with the
    /// workspace and not with the container.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="workspace">The workspace, or <see langword="null"/> for a container without one, which is left as it is.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddStateOf(this IServiceCollection services, Workspace? workspace)
    {
        if (workspace?.Level is null)
            return services;

        IServiceProvider state = workspace.Get<LevelSession>().Services;

        // What several registrations stand for is asked for only by the services that are shared already.
        IEnumerable<Type> shared = new ServiceCollection().AddTombEditorState()
            .Where(static service => service.Lifetime == ServiceLifetime.Singleton && !service.ServiceType.IsGenericTypeDefinition)
            .GroupBy(static service => service.ServiceType)
            .Where(static group => group.Count() == 1)
            .Select(static group => group.Key);

        foreach (Type service in shared)
            services.AddSingleton(service, state.GetRequiredService(service));

        return services.AddSingleton(state.GetRequiredService<ISettings>());
    }
}
