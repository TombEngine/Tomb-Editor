using CustomMessageBox.WPF;
using DarkUI.WPF;
using DarkUI.WPF.Theming;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Dialogs;
using Nickelony.Toolkit.Dialogs.Wpf;
using System;
using System.Windows;
using System.Windows.Media;
using TombLib.Icons;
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
    /// <param name="theme">Color theme to apply at startup. Can be swapped at runtime via <see cref="ThemeManager.Apply" />.</param>
    /// <param name="registerDialogs">Registers the dialogs of the application in the catalog that already holds the shared dialogs.</param>
    /// <returns>A <see cref="ServiceCollection" /> with core services already registered.</returns>
    public static ServiceCollection InitializeWPF(Theme theme = Theme.Dark, Action<DialogCatalog>? registerDialogs = null)
    {
        Localizer.Instance.LoadLanguage("en");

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

        // White glyphs turn dark on light palettes, so icons follow the palette.
        ThemeManager.ThemeDefinitionChanged += ApplyIconInversion;
        ThemeManager.Apply(theme);
        DialogsThemeBridge.Install();

        CMessageBox.WindowStyleOverride = (Style)wpfApp.Resources["CustomWindowStyle"];
        // The legacy DarkUI message box bitmaps, drawn exactly as WinForms shows them.
        CMessageBox.UsePathIconsByDefault = false;
        MessageBoxEscapeHandler.Install();
        CMessageBox.ErrorIconOverride = IconSources.Load("Misc/DarkUI/error");
        CMessageBox.InformationIconOverride = IconSources.Load("Misc/DarkUI/info");
        CMessageBox.QuestionIconOverride = IconSources.Load("Misc/DarkUI/question");
        CMessageBox.WarningIconOverride = IconSources.Load("Misc/DarkUI/warning");

        if (wpfApp.TryFindResource("Brush_Surface_Header") is SolidColorBrush brush)
            CMessageBox.DefaultButtonsPanelBackground = brush;

        // Set up dependency injection.
        var services = new ServiceCollection();

        services.AddSingleton(_ =>
        {
            var catalog = new DialogCatalog();

            registerDialogs?.Invoke(catalog);

            return catalog;
        });
        services.AddSingleton(provider => new DialogService(provider.GetRequiredService<DialogCatalog>().Locator, DialogHost.OwnerResolver, DialogHost.ServiceOptions));
        services.AddSingleton<IDialogService>(provider => provider.GetRequiredService<DialogService>());
        services.AddSingleton<DialogHost>();
        services.AddSingleton<IMessageService, MessageBoxService>();
        services.AddTransient<ILocalizationService, LocalizationService>();

        return services;
    }

    // It subscribes first, and ThemeDefinitionChanged calls its handlers in subscription order: the subscribers that reload icons read the flag after it is set.
    private static void ApplyIconInversion(ThemeDefinition definition)
        => IconSources.InvertColors = !definition.IsDark;
}
