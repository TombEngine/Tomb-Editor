#nullable enable

using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;
using System;
using TombEditor.Controls.Panel3D;
using TombEditor.Features.Dialogs;
using TombEditor.Sessions;
using TombEditor.Viewport;

namespace TombEditor.Composition;

/// <summary>
/// The views slice of the composition root: the views of the main window that take services by constructor.
/// </summary>
public static class TombEditorViewsServiceCollectionExtensions
{
    /// <summary>
    /// Registers what makes the 3D view (<see cref="Panel3D"/>) for an editor. The main window makes one and owns it: the container keeps no view, so it ends none.
    /// </summary>
    /// <param name="services">The service collection, with the services that <see cref="TombEditorServiceCollectionExtensions.AddTombEditorState"/> adds.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorViews(this IServiceCollection services)
    {
        services.TryAddSingleton<Func<Editor, Panel3D>>(static provider => editor => new Panel3D(
            provider.GetRequiredService<ILevelSessionHost>(),
            provider.GetRequiredService<IViewportService>(),
            provider.GetRequiredService<ISectorColoring>(),
            provider.GetRequiredService<CameraRequests>(),
            provider.GetRequiredService<ViewReader>(),
            (instance, owner) => provider.GetRequiredService<ICurrent<ObjectWindows>>().Value.Edit(instance, owner)));

        return services;
    }
}
