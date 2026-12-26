#nullable enable

using Microsoft.Extensions.DependencyInjection;
using System;
using TombLib.Rendering;
using TombLib.Services;
using TombLib.Services.Abstract;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Composition;

/// <summary>
/// The dialog services slice of the composition root: the services of TombLib.WPF that the dialogs and editors of Tomb Editor ask for besides what <c>WPFInitializer</c> registers.
/// </summary>
public static class TombEditorDialogServicesServiceCollectionExtensions
{
    /// <summary>
    /// Registers the color picker, which offers the colors of the scheme that the user chose, and the presets of the custom geometry settings.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="getColorScheme">Returns the color scheme of the settings, read each time the picker opens.</param>
    /// <param name="customColorsChosen">Keeps the custom colors of the scheme after the user confirmed the picker.</param>
    /// <param name="placements">Where the position of the picker is kept.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddTombEditorDialogServices(
        this IServiceCollection services,
        Func<ColorScheme?> getColorScheme,
        Action<ColorScheme>? customColorsChosen = null,
        IWindowPlacementStore? placements = null)
    {
        services.AddSingleton<ICustomGeometrySettingsPresetIOService, CustomGeometrySettingsPresetIOService>();
        services.AddSingleton<IColorPickerService>(_ => new ColorPickerService(getColorScheme, customColorsChosen, placements));

        return services;
    }
}
