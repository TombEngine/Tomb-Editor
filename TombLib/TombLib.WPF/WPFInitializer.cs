using CustomMessageBox.WPF;
using DarkUI.WPF;
using DarkUI.WPF.Theming;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NLog.Extensions.Logging;
using System;
using System.Windows;
using System.Windows.Media;
using TombLib.Icons;
using TombLib.Theming.Wpf;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Theming;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombLib.WPF;

public static class WPFInitializer
{
    /// <summary>
    /// Initializes WPF application, DarkUI theme, and dependency injection services.
    /// </summary>
    /// <param name="theming">
    /// Where the theme choice is stored and where the user themes are read. The theme that the store names is applied at startup, and the choice
    /// can be changed at runtime through the <see cref="AppThemeService" /> that is registered as a singleton. <see langword="null" /> keeps no
    /// choice and starts on the built-in Dark theme, with the user themes folder beside the program.
    /// </param>
    /// <param name="registerDialogs">Registers the dialogs of the application in the catalog that already holds the shared dialogs.</param>
    /// <param name="registerThemeContributors">
    /// Adds the contributors of the application to the theme service, after the application and the DarkUI templates exist and before the stored theme is applied, so the first apply
    /// already carries them and the startup is one swap of the palette. A contributor that is added later makes the theme apply again.
    /// </param>
    /// <returns>A <see cref="ServiceCollection" /> with core services already registered.</returns>
    public static ServiceCollection InitializeWPF(
        AppThemeOptions? theming = null, Action<DialogCatalog>? registerDialogs = null, Action<AppThemeService>? registerThemeContributors = null)
    {
        AppLocalization.Instance.LoadLanguage("en");

        // Initialize WPF resources.
        var wpfApp = new Application
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown
        };

        // Add the DarkUI control templates. Color brushes are added separately via
        // ThemeManager so the palette can be swapped without re-merging templates.
        wpfApp.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/DarkUI.WPF;component/Generic.xaml")
        });

        // The caption buttons of the window style name themselves from these resources, for a screen reader, and every drop-down list with a search takes its texts from them.
        ApplyControlTexts(wpfApp);
        AppLocalization.Instance.PropertyChanged += (_, _) => ApplyControlTexts(wpfApp);

        // White glyphs turn dark on light palettes, so icons follow the palette.
        ThemeManager.ThemeDefinitionChanged += ApplyIconInversion;

        // The service owns the one apply. The dialogs bridge writes into the palette that is about to be swapped in, so the first theme
        // and every later switch is one replace of the palette.
        var themes = new AppThemeService(theming ?? CreateDefaultThemeOptions(), new NLogLoggerFactory().CreateLogger<AppThemeService>());

        _ = themes.AddContributor(new DialogsThemeBridge());
        registerThemeContributors?.Invoke(themes);
        themes.ApplyStored();

        CMessageBox.WindowStyleOverride = (Style)wpfApp.Resources["CustomWindowStyle"];
        // The severity icons of TombLib.Icons, which take their colors from the palette.
        CMessageBox.UsePathIconsByDefault = false;
        MessageBoxEscapeHandler.Install();
        ApplyMessageBoxIcons();

        // A theme switch replaces the brushes of the palette, so the brush of the button strip is read again after each one.
        ApplyMessageBoxButtonsBackground(ThemeManager.Current);
        ThemeManager.ThemeDefinitionChanged += ApplyMessageBoxButtonsBackground;

        // Set up dependency injection.
        var services = new ServiceCollection();

        services.AddSingleton(themes);
        services.AddDialogHost(registerDialogs);
        services.AddSingleton<IMessageService, MessageBoxService>();
        services.AddTransient<ILocalizationService, LocalizationService>();

        return services;
    }

    // DarkUI.WPF has no localization of its own: the resources of the application win over the English defaults of the window style, and the drop-down lists have no defaults.
    private static void ApplyControlTexts(Application application)
    {
        if (!application.Dispatcher.CheckAccess())
        {
            _ = application.Dispatcher.BeginInvoke(new Action(() => ApplyControlTexts(application)));

            return;
        }

        application.Resources["Text_Caption_Minimize"] = AppLocalization.Instance["Common.Minimize"];
        application.Resources["Text_Caption_Maximize"] = AppLocalization.Instance["Common.Maximize"];
        application.Resources["Text_Caption_Restore"] = AppLocalization.Instance["Common.Restore"];
        application.Resources["Text_Caption_Close"] = AppLocalization.Instance["Common.Close"];
        application.Resources["Text_DropDown_Search"] = AppLocalization.Instance["Common.SearchWatermark"];
        application.Resources["Text_DropDown_ClearSearch"] = AppLocalization.Instance["Common.ClearSearch"];
        application.Resources["Text_DropDown_NoItems"] = AppLocalization.Instance["Common.NoItemsFound"];
    }

    // No stored choice: the built-in Dark theme, with the user themes folder of the suite.
    private static AppThemeOptions CreateDefaultThemeOptions()
        => new(ThemeSelectionStore.InMemory(), SuiteUserData.ThemesFolder);

    private static void ApplyMessageBoxIcons()
    {
        CMessageBox.ErrorIconOverride = IconSources.LoadLive("General/severity-error");
        CMessageBox.InformationIconOverride = IconSources.LoadLive("General/severity-info");
        CMessageBox.QuestionIconOverride = IconSources.LoadLive("General/severity-question");
        CMessageBox.WarningIconOverride = IconSources.LoadLive("General/severity-warning");
    }

    private static void ApplyMessageBoxButtonsBackground(ThemeDefinition definition)
    {
        if (Application.Current is { } application && application.Dispatcher.CheckAccess() && application.TryFindResource("Brush_Surface_Header") is SolidColorBrush brush)
            CMessageBox.DefaultButtonsPanelBackground = brush;
    }

    // It subscribes first, and ThemeDefinitionChanged calls its handlers in subscription order: the subscribers that reload icons read the flag after it is set.
    private static void ApplyIconInversion(ThemeDefinition definition)
        => IconSources.InvertColors = !definition.IsDark;
}
