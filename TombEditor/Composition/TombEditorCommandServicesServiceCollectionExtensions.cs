#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombEditor.Commands;
using TombEditor.Commands.LevelFiles;
using TombEditor.Commands.Objects;
using TombEditor.LevelFiles;
using TombLib.Workbench.Settings;

namespace TombEditor.Composition;

/// <summary>
/// Registers the cores of the commands: what the interactive commands, the panels and the windows run.
/// </summary>
public static class TombEditorCommandServicesServiceCollectionExtensions
{
    /// <summary>
    /// Registers the cores of the commands, each one per level session but for those of the level files, which replace the level. The interactive commands ask the open session for a core when a
    /// command runs, so no command keeps the core of a level that closed.
    /// </summary>
    /// <param name="services">The service collection, with the services of a level session.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorCommandServices(this IServiceCollection services)
    {
        // The sectors and the rooms.
        services.TryAddScoped<SectorServices>();
        services.TryAddScoped<RoomServices>();
        services.TryAddScoped<RoomPropertyServices>();
        services.TryAddScoped<RoomSelectionServices>();

        // The objects of the rooms.
        services.TryAddScoped<ObjectServices>();
        services.TryAddScoped<ObjectEdits>();
        services.TryAddScoped<ObjectProperties>();
        services.TryAddScoped<SectorObjectSplit>();

        // The level files: one for the program, because its methods replace the level. A caller that must not write the list of the user registers recent files of its own first.
        services.TryAddSingleton<IRecentLevelFiles>(static provider => new RecentLevelFiles(provider.GetRequiredService<ISettings>()));
        services.TryAddSingleton<LevelFileServices>();
        services.TryAddSingleton<LevelFileDialogs>();
        services.TryAddSingleton<DroppedFiles>();

        return services;
    }
}
