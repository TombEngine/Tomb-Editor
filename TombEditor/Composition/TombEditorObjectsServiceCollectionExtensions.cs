#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombEditor.Commands.Objects;
using TombEditor.Objects;

namespace TombEditor.Composition;

/// <summary>
/// The objects slice of the composition root.
/// </summary>
public static class TombEditorObjectsServiceCollectionExtensions
{
    /// <summary>
    /// Registers the edits of objects: placing, moving, coloring, finding and deleting them, and their properties, each one per level session.
    /// </summary>
    /// <param name="services">The service collection, with the services of a level session that <c>AddTombEditorState</c> adds.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorObjects(this IServiceCollection services)
    {
        services.TryAddScoped<GhostBlockPlacing>();

        return services
            .AddScopedWithEditor(static editor => new GhostBlockShapeEdit(editor))
            .AddScopedWithEditor(static editor => new ObjectColors(editor))
            .AddScopedWithEditor(static editor => new ObjectDeletion(editor))
            .AddScopedWithEditor(static editor => new ObjectLuaProperties(editor))
            .AddScopedWithEditor(static editor => new ObjectPlacing(editor))
            .AddScopedWithEditor(static editor => new ObjectPropertyEdit(editor))
            .AddScopedWithEditor(static editor => new ObjectRemoval(editor))
            .AddScopedWithEditor(static editor => new ObjectSearch(editor))
            .AddScopedWithEditor(static editor => new ObjectTransforms(editor));
    }
}
