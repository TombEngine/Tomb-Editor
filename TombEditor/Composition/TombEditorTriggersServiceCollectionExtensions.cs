#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombEditor.Triggers;

namespace TombEditor.Composition;

/// <summary>
/// The triggers slice of the composition root.
/// </summary>
public static class TombEditorTriggersServiceCollectionExtensions
{
    /// <summary>
    /// Registers the placing of triggers and the deletion of event sets, each one per level session.
    /// </summary>
    /// <param name="services">The service collection, with the services of a level session that <c>AddTombEditorState</c> adds.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorTriggers(this IServiceCollection services)
    {
        services.TryAddScoped<EventSetDeletion>();
        services.TryAddScoped<TriggerPlacing>();

        return services;
    }
}
