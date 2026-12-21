#nullable enable

using Microsoft.Extensions.DependencyInjection;
using TombLib.Workbench.Commands;

namespace TombEditor.Commands;

/// <summary>
/// Registers command groups.
/// </summary>
public static class CommandGroupServiceCollectionExtensions
{
    /// <summary>
    /// Registers a command group: one instance that serves as a contributor of the host and as the claim of its interactive ids, which tells which group declares each entry of the table.
    /// </summary>
    /// <typeparam name="TGroup">The contributor of the group.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection.</returns>
    /// <remarks>
    /// Two registrations of one contributor would declare its commands twice, so the contributor is registered once and the two interfaces forward to it.
    /// </remarks>
    public static IServiceCollection AddCommandGroup<TGroup>(this IServiceCollection services)
        where TGroup : class, ICommandContributor, ICommandGroup
    {
        services.AddSingleton<TGroup>();
        services.AddSingleton<ICommandContributor>(static provider => provider.GetRequiredService<TGroup>());
        services.AddSingleton<ICommandGroup>(static provider => provider.GetRequiredService<TGroup>());

        return services;
    }
}
