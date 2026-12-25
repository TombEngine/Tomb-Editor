#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombEditor.Lights;

namespace TombEditor.Composition;

/// <summary>
/// The lights slice of the composition root.
/// </summary>
public static class TombEditorLightsServiceCollectionExtensions
{
    /// <summary>
    /// Registers the edits of lights, each one per level session.
    /// </summary>
    /// <param name="services">The service collection, with the services of a level session that <c>AddTombEditorState</c> adds.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorLights(this IServiceCollection services)
    {
        services.TryAddScoped<LightEdits>();

        return services;
    }
}
