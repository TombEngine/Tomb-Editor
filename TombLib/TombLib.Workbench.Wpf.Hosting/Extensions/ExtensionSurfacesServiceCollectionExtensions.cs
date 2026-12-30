using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Wpf.Dialogs;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Registers what shows the extensions of a program: their menu, their icons, their items in the status bar, their page in the options and the warning about those that a file misses.
/// </summary>
public static class ExtensionSurfacesServiceCollectionExtensions
{
    /// <summary>
    /// Registers the icons, the theme, the page and the warning.
    /// </summary>
    /// <param name="services">The service collection, with the host of the extensions and the themes of the program.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddExtensionSurfaces(this IServiceCollection services)
    {
        services.TryAddSingleton<ExtensionIcons>();
        services.TryAddSingleton<IProgramTheme, ProgramTheme>();
        services.TryAddSingleton(static provider => new ExtensionInstallDialogs(
            new WorkbenchMessageBoxService(new WorkbenchMessageBoxServiceOptions { GetOwner = ExtensionInstallDialogs.FindActiveWindow }), provider.GetService<ILocalizationService>() ?? new LocalizationService()));
        services.TryAddTransient<ExtensionsViewModel>();

        // The dialogs of a program make the page when the options open: the extensions know the main window, which has the dialogs.
        services.TryAddSingleton<Func<ExtensionsViewModel>>(static provider => provider.GetRequiredService<ExtensionsViewModel>);
        services.TryAddSingleton<MissingExtensionNotice>();

        return services;
    }

    /// <summary>
    /// Registers what fills the menu, what brings the items to the status bar, what reads the keys that are held for a click, what asks for the values of a command and the questions of the extensions, and what shows how far a command is.
    /// </summary>
    /// <param name="services">The service collection, with <see cref="AddExtensionSurfaces"/>, the command host, the texts of the shortcuts and the dialog host with <see cref="AddExtensionDialogs"/>.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddExtensionsMenu(this IServiceCollection services)
    {
        services.TryAddSingleton<ExtensionsMenu>();
        services.TryAddSingleton<IHeldKeys, HeldKeysReader>();
        services.TryAddSingleton<ExtensionStatusBar>();
        services.TryAddSingleton<ICommandValuePrompt>(static provider => new CommandValuePrompt(provider.GetRequiredService<DialogHost>, provider.GetService<IColorPickerService>()));
        services.TryAddSingleton<IMessageBoxService>(static _ => new WorkbenchMessageBoxService());
        services.TryAddSingleton<IQuestionWindows>(static provider => new QuestionWindows(
            provider.GetRequiredService<IMessageBoxService>(), provider.GetRequiredService<DialogHost>, provider.GetRequiredService<ExtensionProgram>(), provider.GetService<ILocalizationService>() ?? new LocalizationService(),
            provider.GetService<IUiDispatcher>()));
        services.TryAddSingleton<ICommandProgressWindows>(static provider => new CommandProgressWindows(provider.GetRequiredService<DialogHost>, provider.GetService<IUiDispatcher>()));

        return services;
    }

    /// <summary>
    /// Adds the dialogs of the extensions to the dialogs of a program.
    /// </summary>
    /// <param name="catalog">The dialogs of the program.</param>
    /// <returns>The catalog.</returns>
    public static DialogCatalog AddExtensionDialogs(this DialogCatalog catalog)
        => catalog.Add<CommandValuesViewModel, CommandValuesWindow>()
            .Add<CommandProgressViewModel, CommandProgressWindow>();
}
