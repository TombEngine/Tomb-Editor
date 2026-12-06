using DarkUI.WPF;
using DarkUI.WPF.Theming;
using Nickelony.Toolkit.Dialogs.Wpf;
using Nickelony.Toolkit.Modal.Wpf;
using System;
using System.Collections.Generic;
using System.Windows;

namespace TombLib.WPF.Theming;

/// <summary>
/// Gives the window and the frame of the dialogs (Modal and Dialogs of the Nickelony toolkit) the DarkUI look: the window style of DarkUI, and the
/// colours of the palette.
/// </summary>
/// <remarks>
/// <para>
/// The theme file of each package that matches the palette comes first (Dark for Dark and Black, Light for the others), and one dictionary of
/// brushes that read palette tokens comes after it. A brush that was merged once is not re-evaluated when the palette dictionaries are swapped, so
/// <see cref="Install"/> merges fresh copies on every <see cref="ThemeManager.ThemeDefinitionChanged"/>.
/// </para>
/// <para>Call <see cref="Install"/> on the UI thread after the application and the DarkUI theme exist, before the first dialog is shown.</para>
/// </remarks>
public static class DialogsThemeBridge
{
    // The key of the DarkUI window style (DarkUI.WPF Window.xaml).
    private const string WindowStyleKey = "CustomWindowStyle";

    private static readonly List<ResourceDictionary> s_dictionaries = [];

    private static bool s_isSubscribed;

    /// <summary>
    /// Gets the location of the dictionary that maps the colour keys of Modal and Dialogs onto the palette. It is the one definition of the mapping: the bridge of the Workbench merges the
    /// same file after the theme files of the other packages, because some of them (the message box) define the same keys and the one merged last wins.
    /// </summary>
    public static Uri DictionaryUri { get; } = new("pack://application:,,,/TombLib.WPF;component/Theming/DialogsThemeBridge.xaml", UriKind.Absolute);

    /// <summary>Merges the theme files and the bridge into the application resources and follows the theme from then on.</summary>
    /// <exception cref="InvalidOperationException">There is no <see cref="Application"/>.</exception>
    public static void Install()
    {
        Application application = Application.Current
            ?? throw new InvalidOperationException("The dialogs bridge needs Application.Current. Call it after the WPF application and the DarkUI theme exist.");

        Remove(application);

        bool isDark = ThemeManager.Current.IsDark;

        Merge(application, isDark ? DialogsResourceKeys.DarkThemeUri : DialogsResourceKeys.LightThemeUri);
        Merge(application, isDark ? ModalResourceKeys.DarkThemeUri : ModalResourceKeys.LightThemeUri);
        Merge(application, DictionaryUri);

        MapModalWindowStyle(application, s_dictionaries[^1]);

        if (s_isSubscribed)
            return;

        ThemeManager.ThemeDefinitionChanged += HandleThemeChanged;
        s_isSubscribed = true;
    }

    /// <summary>
    /// Gives the window of a modal (a message box or a dialog window) the DarkUI window style through <see cref="ModalResourceKeys.ModalWindowStyle"/>, so the window has the frame of the suite
    /// and no system chrome, whichever package opened it. A style of DarkUI that the application does not hold leaves the key to the default style of the package.
    /// </summary>
    /// <param name="application">The application whose resources hold the styles of DarkUI.</param>
    /// <param name="target">The dictionary that receives the style; it is the copy that a swap of the palette replaces.</param>
    public static void MapModalWindowStyle(Application application, ResourceDictionary target)
    {
        if (application.TryFindResource(WindowStyleKey) is Style darkUi)
            target[ModalResourceKeys.ModalWindowStyle] = new Style(typeof(Window), darkUi);
    }

    private static void Merge(Application application, Uri source)
    {
        var dictionary = new ResourceDictionary { Source = source };

        s_dictionaries.Add(dictionary);
        application.Resources.MergedDictionaries.Add(dictionary);
    }

    private static void Remove(Application application)
    {
        foreach (ResourceDictionary dictionary in s_dictionaries)
            _ = application.Resources.MergedDictionaries.Remove(dictionary);

        s_dictionaries.Clear();
    }

    // It subscribes inside InitializeWPF, before the bridge of the Workbench exists, and the event calls its handlers in subscription order: it runs before the Workbench bridge, which merges some of the same files and removes the copies of the old palette.
    private static void HandleThemeChanged(ThemeDefinition definition)
        => Install();
}
