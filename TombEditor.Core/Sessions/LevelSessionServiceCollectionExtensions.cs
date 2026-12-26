using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace TombEditor.Sessions;

/// <summary>
/// Registers what the level session host runs when another session becomes the current one.
/// </summary>
public static class LevelSessionServiceCollectionExtensions
{
    /// <summary>
    /// Makes a service of the level session as soon as its session is the current one, for a service that follows the level whether somebody asks for it or not.
    /// </summary>
    /// <typeparam name="TService">The service, which the caller registers with the lifetime of the session (scoped).</typeparam>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddStartedWithLevelSession<TService>(this IServiceCollection services) where TService : class
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ILevelSessionStart, ServiceStart<TService>>());

        return services;
    }

    /// <summary>
    /// Adds a handover from the previous session to the new one. The handovers run in the order in which they are added.
    /// </summary>
    /// <typeparam name="THandover">The handover.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddLevelSessionHandover<THandover>(this IServiceCollection services) where THandover : class, ILevelSessionHandover
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<ILevelSessionHandover, THandover>());

        return services;
    }

    private sealed class ServiceStart<TService> : ILevelSessionStart where TService : class
    {
        public void Start(LevelSession session)
            => _ = session.Services.GetRequiredService<TService>();
    }
}
