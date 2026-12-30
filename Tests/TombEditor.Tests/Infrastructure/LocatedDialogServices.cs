using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nickelony.Toolkit.Dialogs;
using System.Numerics;
using TombEditor.Composition;
using TombLib.Theming.Wpf;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// The services that the program registers beside the ones of the editor: the texts, the messages, the dialogs, the color picker and the themes. Where the container of a test has none, they are the ones of the
/// service locator at the time of use, where the tests put their fakes. So a test that opens no window needs none.
/// </summary>
internal static class LocatedDialogServices
{
    private static readonly HashSet<Type> s_located = [typeof(ILocalizationService), typeof(IMessageService), typeof(IDialogService), typeof(IColorPickerService), typeof(AppThemeService)];

    /// <summary>Registers the color picker, and the makers of the windows with the services. It comes before the services of the editor.</summary>
    /// <param name="services">The service collection, with the settings.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddLocatedDialogServices(this IServiceCollection services)
    {
        services.TryAddSingleton<IColorPickerService, ColorPicker>();
        services.TryAddSingleton(static provider => new ToolWindows(new Provider(provider), provider.GetRequiredService<ISettings>()));
        services.TryAddScoped(static provider => new LevelWindows(new Provider(provider), provider.GetRequiredService<ISettings>()));

        return services;
    }

    private sealed class ColorPicker : IColorPickerService
    {
        public Vector3? PickColor(Vector3 initialColor, Action<Vector3>? onColorChanged = null)
            => ServiceLocator.ResolveService<IColorPickerService>().PickColor(initialColor, onColorChanged);
    }

    // The services of a container, and those of the service locator for what the container has not.
    private sealed class Provider(IServiceProvider services) : IServiceProvider, IServiceProviderIsService
    {
        public object? GetService(Type serviceType)
        {
            if (serviceType == typeof(IServiceProviderIsService))
                return this;

            object? service = services.GetService(serviceType);

            if (!s_located.Contains(serviceType) || service is not (null or ColorPicker))
                return service;

            return ServiceLocator.Current?.GetService(serviceType) ?? throw new InvalidOperationException($"Service of type {serviceType.FullName} is not registered.");
        }

        public bool IsService(Type serviceType)
            => s_located.Contains(serviceType) || services.GetRequiredService<IServiceProviderIsService>().IsService(serviceType);
    }
}
