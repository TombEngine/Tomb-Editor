#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombEditor.Commands;
using TombEditor.Commands.EnemyPathfinding;
using TombEditor.Commands.LevelGuide;
using TombEditor.Commands.LevelInfo;
using TombEditor.Commands.LightingAssistant;
using TombEditor.Commands.Placeables;
using TombEditor.Commands.Playability;
using TombEditor.Commands.Rules;
using TombEditor.Commands.Seams;
using TombEditor.Commands.Spatial;
using TombEditor.Commands.TexturingAssistant;
using TombEditor.Commands.TextViews;
using TombEditor.Sessions;

namespace TombEditor.Composition;

/// <summary>
/// Registers the cores of the commands: what the command groups run for the user and for an agent.
/// </summary>
public static class TombEditorCommandServicesServiceCollectionExtensions
{
    /// <summary>
    /// Registers the cores of the commands, each one per level session. The command groups live as long as the program: they take a handle on a core
    /// (<see cref="ICurrent{T}"/>) and ask the open session for it when a command runs, so no command keeps the core of a level that closed.
    /// </summary>
    /// <param name="services">The service collection, with the services of a level session.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorCommandServices(this IServiceCollection services)
    {
        // The queries.
        services.TryAddScoped<ILevelGuideServices, LevelGuideServices>();
        services.TryAddScoped<ILevelInfoServices, LevelInfoServices>();
        services.TryAddScoped<ILightingAssistantServices, LightingAssistantServices>();
        services.TryAddScoped<IPathfindingServices, PathfindingServices>();
        services.TryAddScoped<IPlaceablesServices, PlaceablesServices>();
        services.TryAddScoped<IPlayabilityServices, PlayabilityServices>();
        services.TryAddScoped<ISeamServices, SeamServices>();
        services.TryAddScoped<ISpatialServices, SpatialServices>();
        services.TryAddScoped<ITextViewServices, TextViewServices>();
        services.TryAddScoped<ITexturingAssistantServices, TexturingAssistantServices>();

        // The edits that exist twice: the ones of the user select what they made, the ones of an agent leave the selection of the user alone. Each is registered as itself, never as
        // the interface or the class that both have, so a class gets the ones that it names.
        services.TryAddScoped<AgentSectorServices>();
        services.TryAddScoped<UserSectorServices>();

        // The settings of the level.
        services.TryAddScoped<IRulesServices, RulesServices>();

        return services;
    }
}
