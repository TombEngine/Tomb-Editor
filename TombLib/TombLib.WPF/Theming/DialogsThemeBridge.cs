using DarkUI.WPF;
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
/// <see cref="Install"/> merges fresh copies on every <see cref="ThemeManager.ThemeChanged"/>.
/// </para>
/// <para>Call <see cref="Install"/> on the UI thread after the application and the DarkUI theme exist, before the first dialog is shown.</para>
/// </remarks>
public static class DialogsThemeBridge
{
    // The key of the DarkUI window style (DarkUI.WPF Window.xaml).
    private const string WindowStyleKey = "CustomWindowStyle";

    private static readonly Uri s_dictionaryUri = new("pack://application:,,,/TombLib.WPF;component/Theming/DialogsThemeBridge.xaml", UriKind.Absolute);
    private static readonly List<ResourceDictionary> s_dictionaries = [];

    private static bool s_isSubscribed;

    /// <summary>Merges the theme files and the bridge into the application resources and follows the theme from then on.</summary>
    /// <exception cref="InvalidOperationException">There is no <see cref="Application"/>.</exception>
    public static void Install()
    {
        Application application = Application.Current
            ?? throw new InvalidOperationException("The dialogs bridge needs Application.Current. Call it after the WPF application and the DarkUI theme exist.");

        Remove(application);

        bool isDark = Defaults.CurrentTheme is Theme.Dark or Theme.Black;

        Merge(application, isDark ? DialogsResourceKeys.DarkThemeUri : DialogsResourceKeys.LightThemeUri);
        Merge(application, isDark ? ModalResourceKeys.DarkThemeUri : ModalResourceKeys.LightThemeUri);
        Merge(application, s_dictionaryUri);

        if (application.TryFindResource(WindowStyleKey) is Style darkUi)
            s_dictionaries[^1][ModalResourceKeys.ModalWindowStyle] = new Style(typeof(Window), darkUi);

        if (s_isSubscribed)
            return;

        ThemeManager.ThemeChanged += HandleThemeChanged;
        s_isSubscribed = true;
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

    private static void HandleThemeChanged(Theme theme)
        => Install();
}
