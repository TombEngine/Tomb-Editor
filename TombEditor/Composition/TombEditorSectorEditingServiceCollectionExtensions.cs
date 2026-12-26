#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombEditor.SectorEditing;

namespace TombEditor.Composition;

/// <summary>
/// The sector editing slice of the composition root.
/// </summary>
public static class TombEditorSectorEditingServiceCollectionExtensions
{
    /// <summary>
    /// Registers the edits of sectors that the mouse makes in the 3D view, each one per level session.
    /// </summary>
    /// <param name="services">The service collection, with the services of a level session that <c>AddTombEditorState</c> adds.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorSectorEditing(this IServiceCollection services)
    {
        services.TryAddScoped<SectorGestures>();

        return services;
    }
}
