using System;
using System.Windows;
using DarkUI.WPF;

namespace TombLib.Workbench.Wpf.Theming;

/// <summary>
/// Maps the colour keys of the Nickelony controls (QuickPick, TreeList, MessageBox, FindBar, the change review panel and the
/// docking presenter) onto the DarkUI palette tokens, so every Nickelony control follows the DarkUI theme (Dark, Black, Light
/// and Classic).
/// </summary>
/// <remarks>
/// <para>
/// The mapping is one resource dictionary of brushes that read palette tokens through <c>DynamicResource</c>, and no colour is fixed in
/// it. <see cref="Install"/> merges it into the application resources and follows <see cref="ThemeManager.ThemeChanged"/>: a brush
/// that was merged once is not re-evaluated when the palette dictionaries are swapped, so a new copy of the dictionary is merged on
/// every palette swap, which is also how <see cref="ThemeManager"/> swaps the palette.
/// </para>
/// <para>
/// Call <see cref="Install"/> on the UI thread after the application and the DarkUI theme exist, before the first Nickelony control is
/// created.
/// </para>
/// </remarks>
public static class NickelonyThemeBridge
{
    /// <summary>Gets the location of the dictionary that holds the mapping.</summary>
    public static Uri DictionaryUri { get; } = new("pack://application:,,,/TombLib.Workbench.Wpf;component/Theming/NickelonyThemeBridge.xaml", UriKind.Absolute);

    private static ResourceDictionary? s_dictionary;
    private static bool s_isSubscribed;

    /// <summary>Gets the dictionary that is merged into the application now, or <see langword="null"/> before <see cref="Install"/>.</summary>
    public static ResourceDictionary? Current => s_dictionary;

    /// <summary>
    /// Merges the bridge into the application resources and keeps it current while the theme changes.
    /// </summary>
    /// <exception cref="InvalidOperationException">There is no <see cref="Application"/>.</exception>
    public static void Install()
    {
        Application application = Application.Current
            ?? throw new InvalidOperationException("The theme bridge needs Application.Current. Call it after the WPF application and the DarkUI theme exist.");

        if (s_dictionary is not null)
            application.Resources.MergedDictionaries.Remove(s_dictionary);

        s_dictionary = new ResourceDictionary { Source = DictionaryUri };
        application.Resources.MergedDictionaries.Add(s_dictionary);

        if (s_isSubscribed)
            return;

        ThemeManager.ThemeChanged += HandleThemeChanged;
        s_isSubscribed = true;
    }

    /// <summary>
    /// Removes the bridge and stops following the theme, for a test that needs a clean application.
    /// </summary>
    public static void Uninstall()
    {
        if (s_isSubscribed)
        {
            ThemeManager.ThemeChanged -= HandleThemeChanged;
            s_isSubscribed = false;
        }

        if (s_dictionary is not null)
        {
            Application.Current?.Resources.MergedDictionaries.Remove(s_dictionary);
            s_dictionary = null;
        }
    }

    private static void HandleThemeChanged(Theme theme)
        => Install();
}
