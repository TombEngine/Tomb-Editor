#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombEditor.Commands;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands.Lights;
using TombEditor.Commands.Modes;
using TombEditor.Commands.Navigation;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Shell;
using TombEditor.Commands.Texturing;
using TombEditor.Commands.View;
using TombEditor.LevelBuild;

namespace TombEditor.Composition;

/// <summary>
/// Registers the bodies of the interactive commands.
/// </summary>
public static class TombEditorInteractiveCommandsServiceCollectionExtensions
{
    /// <summary>
    /// Registers the classes that hold the bodies of the interactive commands, each one per level session. The command table asks the open session for them when a command runs.
    /// </summary>
    /// <param name="services">The service collection, with the services of a level session.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorInteractiveCommands(this IServiceCollection services)
    {
        // The cores of the agent as the commands of the user run them: they also select what they made. The agent has its own, which leave the selection alone.
        services.AddScopedWithEditor(ObjectServices.For);
        services.AddScopedWithEditor(static editor => new RoomServices(new EditorAccessor(() => editor), selectResults: true));
        services.AddScopedWithEditor(SectorServices.For);

        services.TryAddScoped<SectorSelectionArguments>();

        services.TryAddScoped<ClipboardInteractiveCommands>();
        services.TryAddScoped<FlybyCameraEditing>();
        services.TryAddScoped<GeneralInteractiveCommands>();
        services.TryAddScoped<GeometryInteractiveCommands>();
        services.TryAddScoped<GhostBlockDiagonalCommands>();
        services.TryAddScoped<LevelBuildDialogs>();
        services.TryAddScoped<LightInteractiveCommands>();
        services.TryAddScoped<NavigationInteractiveCommands>();
        services.TryAddScoped<ObjectDeletionCommands>();
        services.TryAddScoped<ObjectInteractiveCommands>();
        services.TryAddScoped<ObjectPlacement>();
        services.TryAddScoped<ObjectPlacementCommands>();
        services.TryAddScoped<ObjectSelectionCommands>();
        services.TryAddScoped<ObjectWindowEditing>();
        services.TryAddScoped<PortalInteractiveCommands>();
        services.TryAddScoped<RoomFileInteractiveCommands>();
        services.TryAddScoped<RoomInteractiveCommands>();
        services.TryAddScoped<RoomStructureCommands>();
        services.TryAddScoped<SectorClipboard>();
        services.TryAddScoped<SectorInteractiveCommands>();
        services.TryAddScoped<SettingsInteractiveCommands>();
        services.TryAddScoped<TexturingInteractiveCommands>();
        services.TryAddScoped<ViewInteractiveCommands>();
        services.TryAddScoped<WindowInteractiveCommands>();

        return services;
    }
}
