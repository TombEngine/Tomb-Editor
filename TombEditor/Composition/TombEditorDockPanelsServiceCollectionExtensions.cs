#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TombEditor.Features.DockableViews.ContentBrowser;
using TombEditor.Features.DockableViews.PalettePanel;
using TombEditor.Features.DockableViews.RoomOptionsPanel;
using TombEditor.LevelProblems;
using TombEditor.Texturing;

namespace TombEditor.Composition;

/// <summary>
/// The panels slice of the composition root: what the panels of the main window change in the open level.
/// </summary>
public static class TombEditorDockPanelsServiceCollectionExtensions
{
    /// <summary>Registers the edits of the panels, each one per level session, and the texts of the level checks. The panels themselves are made by the main window and get their services from <see cref="DockPanels"/>, which is there once.</summary>
    /// <param name="services">The service collection, with the services of a level session.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorDockPanels(this IServiceCollection services)
    {
        services.TryAddSingleton(static provider => new DockPanels(provider));
        services.TryAddSingleton<IFindingTexts, LocalizedFindingTexts>();

        services.TryAddScoped<ContentBrowserActions>();
        services.TryAddScoped<IgnoredFindingEdits>();
        services.TryAddScoped<LevelSettingsChoices>();
        services.TryAddScoped<LevelTextureRequests>();
        services.TryAddScoped<PaletteColorEdits>();
        services.TryAddScoped<RoomOptionEdits>();

        return services;
    }
}
