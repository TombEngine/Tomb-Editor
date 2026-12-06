using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using DarkUI.WPF;
using DarkUI.WPF.Theming;
using Nickelony.CodeKit.Documents.Views.Wpf;
using Nickelony.CodeKit.Editor.Wpf;
using Nickelony.CodeKit.LanguageFeatures.Wpf;
using Nickelony.CodeKit.Markdown.Wpf;
using Nickelony.Toolkit.Dialogs.Wpf;
using Nickelony.Toolkit.Docking.AvalonDock.Wpf;
using Nickelony.Toolkit.DragAndDrop.Wpf;
using Nickelony.Toolkit.MessageBox.Wpf;
using Nickelony.Toolkit.Modal.Wpf;
using Nickelony.Toolkit.QuickPick.Wpf;
using Nickelony.Toolkit.TreeList.Wpf;
using TombLib.WPF.Theming;

namespace TombLib.Workbench.Wpf.Theming;

/// <summary>
/// Maps the colour keys of the Nickelony controls (QuickPick, TreeList, MessageBox, Modal, Dialogs, FindBar, the language feature popups, the Markdown
/// renderer, the change review panel and the docking presenter) onto the DarkUI palette, so every Nickelony control follows the DarkUI
/// theme (Dark, Black, Light and Classic).
/// </summary>
/// <remarks>
/// <para>
/// There are two layers, and the second wins. The first is the theme file of each package that matches the palette (<c>Dark.xaml</c> for
/// Dark and Black, <c>Light.xaml</c> for Light and Classic): without it a key that nothing maps falls back to the Light values that
/// <c>Generic.xaml</c> of the package merges, which is black text on a dark popup. The second is one resource dictionary of brushes that
/// read palette tokens through <c>DynamicResource</c>, and no colour is fixed in it.
/// </para>
/// <para>
/// <see cref="Install"/> merges both into the application resources and follows <see cref="ThemeManager.ThemeDefinitionChanged"/>: a brush that was
/// merged once is not re-evaluated when the palette dictionaries are swapped, so a new copy of the dictionary is merged on every palette
/// swap, which is also how <see cref="ThemeManager"/> swaps the palette. A colour that a theme of the editor writes into the application
/// resources outranks both layers.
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

    /// <summary>Gets the location of the dictionary of the flat button and toggle styles of the bars.</summary>
    public static Uri FlatControlsUri { get; } = new("pack://application:,,,/TombLib.Workbench.Wpf;component/Theming/FlatControls.xaml", UriKind.Absolute);

    private static readonly List<ResourceDictionary> s_packageDictionaries = [];

    private static ResourceDictionary? s_dictionary;
    private static ResourceDictionary? s_flatDictionary;
    private static ResourceDictionary? s_dialogsDictionary;
    private static bool s_isSubscribed;

    /// <summary>Gets the dictionary that is merged into the application now, or <see langword="null"/> before <see cref="Install"/>.</summary>
    public static ResourceDictionary? Current => s_dictionary;

    /// <summary>Gets the theme files of the packages that match a built-in palette, in the order that they are merged.</summary>
    /// <param name="palette">The palette of the window.</param>
    /// <returns>The Dark files for the Dark and Black palettes, and the Light files for the others.</returns>
    public static IReadOnlyList<Uri> GetPackageThemeUris(Theme palette)
        => GetPackageThemeUris(ThemeDefinition.FromBuiltIn(palette));

    /// <summary>Gets the theme files of the packages that match a theme, in the order that they are merged.</summary>
    /// <param name="theme">The theme of the window; a user theme picks the files by its kind, not by its base palette.</param>
    /// <returns>The Dark files for a dark theme, and the Light files for the others.</returns>
    public static IReadOnlyList<Uri> GetPackageThemeUris(ThemeDefinition theme)
        => theme.IsDark
            ?
            [
                DialogsResourceKeys.DarkThemeUri,
                DragAndDropResourceKeys.DarkThemeUri,
                EditorAvalonDockResourceKeys.DarkThemeUri,
                DocumentViewsResourceKeys.DarkThemeUri,
                EditorResourceKeys.DarkThemeUri,
                LanguageFeaturesResourceKeys.DarkThemeUri,
                MarkdownResourceKeys.DarkThemeUri,
                MessageBoxResourceKeys.DarkThemeUri,
                ModalResourceKeys.DarkThemeUri,
                QuickPickResourceKeys.DarkThemeUri,
                TreeListResourceKeys.DarkThemeUri
            ]
            :
            [
                DialogsResourceKeys.LightThemeUri,
                DragAndDropResourceKeys.LightThemeUri,
                EditorAvalonDockResourceKeys.LightThemeUri,
                DocumentViewsResourceKeys.LightThemeUri,
                EditorResourceKeys.LightThemeUri,
                LanguageFeaturesResourceKeys.LightThemeUri,
                MarkdownResourceKeys.LightThemeUri,
                MessageBoxResourceKeys.LightThemeUri,
                ModalResourceKeys.LightThemeUri,
                QuickPickResourceKeys.LightThemeUri,
                TreeListResourceKeys.LightThemeUri
            ];

    /// <summary>Tells whether a built-in palette has a dark surface, so the Dark files of the packages suit it.</summary>
    /// <param name="palette">The palette of the window.</param>
    public static bool IsDark(Theme palette)
        => ThemeDefinition.FromBuiltIn(palette).IsDark;

    /// <summary>
    /// Merges the theme files of the packages and the bridge into the application resources and keeps them current while the theme changes.
    /// </summary>
    /// <exception cref="InvalidOperationException">There is no <see cref="Application"/>.</exception>
    public static void Install()
    {
        Application application = Application.Current
            ?? throw new InvalidOperationException("The theme bridge needs Application.Current. Call it after the WPF application and the DarkUI theme exist.");

        RemoveDictionaries(application);

        // The files of the packages come first, so the bridge outranks them.
        foreach (Uri uri in GetPackageThemeUris(ThemeManager.Current))
        {
            // The files of Dialogs and Modal are merged at startup by the dialog bridge of TombLib.WPF, which every application installs.
            if (application.Resources.MergedDictionaries.Any(existing => existing.Source == uri))
                continue;

            var dictionary = new ResourceDictionary { Source = uri };

            s_packageDictionaries.Add(dictionary);
            application.Resources.MergedDictionaries.Add(dictionary);
        }

        s_dictionary = new ResourceDictionary { Source = DictionaryUri };
        application.Resources.MergedDictionaries.Add(s_dictionary);

        MapFindBarStyles(application, s_dictionary);

        // The colour keys and the window style of Modal and Dialogs are defined once, by the dialogs bridge of TombLib.WPF. They are merged here as well, after the files of the packages
        // (the message box defines the same keys, and the one merged last wins), as a fresh copy on each palette swap.
        s_dialogsDictionary = new ResourceDictionary { Source = DialogsThemeBridge.DictionaryUri };
        application.Resources.MergedDictionaries.Add(s_dialogsDictionary);

        DialogsThemeBridge.MapModalWindowStyle(application, s_dialogsDictionary);

        // Its brushes read palette tokens, so it is merged again on each swap like the bridge.
        s_flatDictionary = new ResourceDictionary { Source = FlatControlsUri };
        application.Resources.MergedDictionaries.Add(s_flatDictionary);

        if (s_isSubscribed)
            return;

        ThemeManager.ThemeDefinitionChanged += HandleThemeChanged;
        s_isSubscribed = true;
    }

    /// <summary>
    /// Removes the bridge and stops following the theme, for a test that needs a clean application.
    /// </summary>
    public static void Uninstall()
    {
        if (s_isSubscribed)
        {
            ThemeManager.ThemeDefinitionChanged -= HandleThemeChanged;
            s_isSubscribed = false;
        }

        if (Application.Current is { } application)
            RemoveDictionaries(application);
    }

    /// <summary>
    /// Gives the primitives of the find bar of the editor the DarkUI styles that the rest of the suite uses, through the style keys of the package: the flat icon button
    /// for the buttons and for the arrow of the split button, the flat toolbar switch, the transparent text box that sits inside the frame of the bar, and the combo box.
    /// The package draws the primitives square, and so do these styles, so the bar has no rounded corner of its own.
    /// </summary>
    /// <param name="application">The application whose resources hold the styles of DarkUI.</param>
    /// <param name="target">The dictionary that receives the styles; it is the copy that a swap of the palette replaces.</param>
    private static void MapFindBarStyles(Application application, ResourceDictionary target)
    {
        Map(application, target, EditorResourceKeys.FindBarButtonStyle, typeof(Button), "ButtonFlatIconOnly");
        Map(application, target, EditorResourceKeys.FindBarSplitButtonStyle, typeof(Button), "ButtonFlatIconOnly");
        Map(application, target, EditorResourceKeys.FindBarToggleButtonStyle, typeof(ToggleButton), ToolBar.ToggleButtonStyleKey);
        Map(application, target, EditorResourceKeys.FindBarInputStyle, typeof(TextBox), "FlatDarkTextBox");
        Map(application, target, EditorResourceKeys.FindBarComboBoxStyle, typeof(ComboBox), typeof(ComboBox));
    }

    // A style of DarkUI that the application does not hold leaves the key to the default style of the package.
    private static void Map(Application application, ResourceDictionary target, object key, Type targetType, object darkUiKey)
    {
        if (application.TryFindResource(darkUiKey) is Style darkUi)
            target[key] = new Style(targetType, darkUi);
    }

    private static void RemoveDictionaries(Application application)
    {
        foreach (ResourceDictionary dictionary in s_packageDictionaries)
            application.Resources.MergedDictionaries.Remove(dictionary);

        s_packageDictionaries.Clear();

        if (s_dictionary is not null)
            application.Resources.MergedDictionaries.Remove(s_dictionary);

        s_dictionary = null;

        if (s_dialogsDictionary is not null)
            application.Resources.MergedDictionaries.Remove(s_dialogsDictionary);

        s_dialogsDictionary = null;

        if (s_flatDictionary is not null)
            application.Resources.MergedDictionaries.Remove(s_flatDictionary);

        s_flatDictionary = null;
    }

    private static void HandleThemeChanged(ThemeDefinition theme)
        => Install();
}
