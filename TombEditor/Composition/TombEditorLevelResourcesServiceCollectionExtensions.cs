#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombEditor.LevelResources;

namespace TombEditor.Composition;

/// <summary>
/// The level resources slice of the composition root.
/// </summary>
public static class TombEditorLevelResourcesServiceCollectionExtensions
{
    /// <summary>
    /// Registers the wads, sound catalogs and imported geometry of the level and their files, each one per level session.
    /// </summary>
    /// <param name="services">The service collection, with the services of a level session that <c>AddTombEditorState</c> adds.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorLevelResources(this IServiceCollection services)
    {
        services.TryAddScoped<WadAndCatalogFiles>();

        return services
            .AddScopedWithEditor(static editor => new ImportedGeometryFiles(editor))
            .AddScopedWithEditor(static editor => new LevelWadFiles(editor))
            .AddScopedWithEditor(static editor => new ResourceReplacement(editor))
            .AddScopedWithEditor(static editor => new RoomGeometryFiles(editor));
    }
}
