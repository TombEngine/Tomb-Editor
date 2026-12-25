#nullable enable

using Microsoft.Extensions.DependencyInjection;
using TombEditor.Texturing;

namespace TombEditor.Composition;

/// <summary>
/// The texturing slice of the composition root.
/// </summary>
public static class TombEditorTexturingServiceCollectionExtensions
{
    /// <summary>
    /// Registers the texturing of faces and the texture files of the level, each one per level session.
    /// </summary>
    /// <param name="services">The service collection, with the services of a level session that <c>AddTombEditorState</c> adds.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorTexturing(this IServiceCollection services)
    {
        return services
            .AddScopedWithEditor(static editor => new FaceTextureClicks(editor))
            .AddScopedWithEditor(static editor => new FaceTexturing(editor))
            .AddScopedWithEditor(static editor => new LevelTextureFiles(editor));
    }
}
