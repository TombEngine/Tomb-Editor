using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Extensions.Wpf;
using TombLib.Workbench.Dialogs;
using TombLib.Workbench.Wpf.Dialogs;
using TombLib.Workbench.Wpf.Extensions.Panels;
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
            new WorkbenchMessageBoxService(new WorkbenchMessageBoxServiceOptions { GetOwner = ExtensionInstallDialogs.FindActiveWindow }), GetTexts(provider)));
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
            provider.GetRequiredService<IMessageBoxService>(), provider.GetRequiredService<DialogHost>, provider.GetRequiredService<ExtensionProgram>(), GetTexts(provider),
            provider.GetService<IUiDispatcher>()));
        services.TryAddSingleton<ICommandProgressWindows>(static provider => new CommandProgressWindows(provider.GetRequiredService<DialogHost>, provider.GetService<IUiDispatcher>()));

        return services;
    }

    /// <summary>
    /// Registers the windows of the extensions (<see cref="IExtensionWindows"/>) and what takes the faults of their contents.
    /// </summary>
    /// <param name="services">The service collection, with <see cref="AddExtensionsMenu"/> and the <see cref="IExtensionWindowSettings"/> of the program.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddExtensionWindows(this IServiceCollection services)
    {
        services.TryAddSingleton(static provider => new ExtensionContents(provider.GetRequiredService<ExtensionNotices>(), provider.GetRequiredService<ExtensionRuns>(), GetTexts(provider), provider.GetService<TimeProvider>()));
        services.TryAddSingleton<ExtensionFaults>();
        services.TryAddSingleton<ExtensionWindowPlaces>();
        services.TryAddSingleton(static provider => new ExtensionWindows(
            provider.GetRequiredService<IProgram>(), provider.GetRequiredService<ExtensionContents>(), provider.GetRequiredService<ExtensionQuestions>(), provider.GetRequiredService<IQuestionWindows>(),
            provider.GetRequiredService<DialogHost>, provider.GetRequiredService<ExtensionWindowPlaces>(), GetTexts(provider), provider.GetService<IUiDispatcher>()));
        services.AddSingleton(static provider => ExtensionService.CreateForEach(extension => provider.GetRequiredService<ExtensionWindows>().For(extension)));

        return services;
    }

    /// <summary>
    /// Registers the panels of the extensions (<see cref="IExtensionPanels"/>) with their commands. The main window attaches what shows them (<see cref="ExtensionPanels.Attach"/>), such as <see cref="ToolWindowPanels"/>.
    /// </summary>
    /// <param name="services">The service collection, with <see cref="AddExtensionWindows"/>.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddExtensionPanels(this IServiceCollection services)
    {
        services.TryAddSingleton(static provider => new ExtensionPanels(
            provider.GetRequiredService<ExtensionHost>(), provider.GetRequiredService<IProgram>(), provider.GetRequiredService<ExtensionContents>(), provider.GetRequiredService<IQuestionWindows>(),
            provider.GetRequiredService<ICommandStates>(), GetTexts(provider), provider.GetService<IUiDispatcher>()));
        services.TryAddSingleton<IPanelCommands>(static provider => provider.GetRequiredService<ExtensionPanels>());
        services.TryAddSingleton(static provider => new ToolWindowPanels(
            provider.GetRequiredService<ExtensionPanels>(), provider.GetRequiredService<DialogHost>, provider.GetRequiredService<ExtensionWindowPlaces>(), provider.GetRequiredService<IExtensionWindowSettings>()));
        services.AddSingleton(static provider => ExtensionService.CreateForEach(extension => provider.GetRequiredService<ExtensionPanels>().For(extension)));

        return services;
    }

    /// <summary>
    /// Adds the dialogs of the extensions to the dialogs of a program.
    /// </summary>
    /// <param name="catalog">The dialogs of the program.</param>
    /// <returns>The catalog.</returns>
    public static DialogCatalog AddExtensionDialogs(this DialogCatalog catalog)
        => catalog.Add<CommandValuesViewModel, CommandValuesWindow>()
            .Add<CommandProgressViewModel, CommandProgressWindow>()
            .Add<ExtensionWindowViewModel, ExtensionWindowView>();

    private static ILocalizationService GetTexts(IServiceProvider provider)
        => provider.GetService<ILocalizationService>() ?? new LocalizationService();
}
