#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System;
using TombEditor.Controls;
using TombEditor.Events;
using TombEditor.ExtensionHosting;
using TombEditor.LevelFiles;
using TombEditor.Features.ColorEditing;
using TombEditor.Features.Dialogs;
using TombEditor.Features.Dialogs.AnimatedTextures;
using TombEditor.Features.Dialogs.ChooseRoom;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Features.Dialogs.QuickItemGroup;
using TombEditor.Features.Dialogs.ResizeRoom;
using TombEditor.Features.Dialogs.Search;
using TombEditor.Features.Dialogs.SelectRoomByTags;
using TombEditor.Features.Dialogs.Transform;
using TombEditor.Features.Dialogs.Trigger;

namespace TombEditor.Composition;

/// <summary>
/// The windows slice of the composition root: what makes the windows of the editor and what their view models hear and read.
/// </summary>
public static class TombEditorWindowsServiceCollectionExtensions
{
    /// <summary>Registers what makes the windows, what opens the ones that stay open, the messages for the views, and what the texture maps read.</summary>
    /// <param name="services">The service collection, with the services of a level session and the settings.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorWindows(this IServiceCollection services)
    {
        services.TryAddSingleton<ViewMessages>();
        services.TryAddSingleton(static provider => ActivatorUtilities.CreateInstance<EditorStart>(provider, (Func<ExtensionNodeCatalogs>)provider.GetRequiredService<ExtensionNodeCatalogs>));
        services.TryAddSingleton<OpenLevelFile>();
        services.TryAddSingleton<TextureMapSource>();
        services.TryAddSingleton<ToolWindows>();

        services.TryAddSingleton<AnimatedTexturesTool>();
        services.TryAddSingleton<EventSetEditorLevel>();
        services.TryAddSingleton<EventSetEditorTool>();

        services.TryAddScoped<LevelWindows>();
        services.TryAddScoped<SearchResultDeletion>();

        services.TryAddScoped<ObjectWindows>();
        services.TryAddScoped<ObjectColorPicking>();
        services.TryAddScoped<TriggerDialog>();
        services.TryAddScoped<TransformDialog>();
        services.TryAddScoped<QuickItemGroupDialog>();

        services.TryAddScoped<AmbientLightEditor>();
        services.TryAddScoped<PortalDestinationDialog>();
        services.TryAddScoped<RoomCropDialog>();
        services.TryAddScoped<RoomTagsDialog>();

        return services;
    }
}
