using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Dialogs.Wpf;
using System;

namespace TombLib.WPF.Dialogs;

/// <summary>Registers the dialog host of an application and what it is made of.</summary>
public static class DialogHostServiceCollectionExtensions
{
    /// <summary>
    /// Registers the <see cref="DialogCatalog"/>, the <see cref="DialogService"/> over its locator (also as <see cref="IDialogService"/>) and the <see cref="DialogHost"/>, all
    /// singletons. The catalog and the service are made by factories, so building a container with <c>ValidateOnBuild</c> makes no window and no view.
    /// </summary>
    /// <param name="services">The services of the application.</param>
    /// <param name="registerDialogs">Registers the dialogs of the application in the catalog that already holds the shared dialogs.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddDialogHost(this IServiceCollection services, Action<DialogCatalog>? registerDialogs = null)
    {
        services.AddSingleton(_ =>
        {
            var catalog = new DialogCatalog();

            registerDialogs?.Invoke(catalog);

            return catalog;
        });
        services.AddSingleton(provider => new DialogService(provider.GetRequiredService<DialogCatalog>().Locator, DialogHost.OwnerResolver, DialogHost.ServiceOptions));
        services.AddSingleton<IDialogService>(provider => provider.GetRequiredService<DialogService>());
        services.AddSingleton<DialogHost>();

        return services;
    }
}
