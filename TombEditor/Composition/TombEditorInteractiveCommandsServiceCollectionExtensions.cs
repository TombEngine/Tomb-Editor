#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using System;
using TombEditor.Commands;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands.Lights;
using TombEditor.Commands.Modes;
using TombEditor.Commands.Navigation;
using TombEditor.Commands.Objects;
using TombEditor.Commands.Shell;
using TombEditor.Commands.Texturing;
using TombEditor.Commands.View;
using TombEditor.Features.Panel3D.ObjectBrush;
using TombEditor.LevelBuild;
using TombEditor.LevelProblems;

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
        services.TryAddSingleton(Random.Shared);
        services.TryAddScoped<SectorSelectionArguments>();

        services.TryAddScoped<ClipboardInteractiveCommands>();
        services.TryAddScoped<FlybyCameraEditing>();
        services.TryAddScoped<GeneralInteractiveCommands>();
        services.TryAddScoped<GeometryInteractiveCommands>();
        services.TryAddScoped<GhostBlockDiagonalCommands>();
        services.TryAddScoped<LevelBuildDialogs>();
        services.TryAddScoped<LevelCheckCommand>();
        services.TryAddScoped<LevelClipboard>();
        services.TryAddScoped<LightInteractiveCommands>();
        services.TryAddScoped<NavigationInteractiveCommands>();
        services.TryAddScoped<ObjectBrushFill>();
        services.TryAddScoped<ObjectBrushPicking>();
        services.TryAddScoped<ObjectBrushPlacement>();
        services.TryAddScoped<ObjectBrushStroke>();
        services.TryAddScoped<ObjectClickPlacement>();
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
