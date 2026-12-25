using Microsoft.Extensions.DependencyInjection;
using TombEditor.Composition;
using TombEditor.Sessions;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// The state of an editor of a test in a second container. An editor that is made without services has a container of its own for its state, and the tests of the commands build the container of the
/// program over it: with the state shared, both hold the same services, the open level session among them, as in the program, where there is one container.
/// </summary>
internal static class EditorStateSharing
{
    /// <summary>
    /// Registers the services that hold the state of an editor, before the registrations of the program, which keep them. They are registered as instances, so they end with the
    /// editor and not with the container.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="editor">The editor, or <see langword="null"/> for a container without one, which is left as it is.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddStateOf(this IServiceCollection services, Editor? editor)
    {
        if (editor?.Level is null)
            return services;

        IServiceProvider state = editor.Service<LevelSession>().Services;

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
