using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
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
using TombLib.Theming.Wpf;
using TombLib.WPF.Theming;

namespace TombLib.Workbench.Wpf.Theming;

/// <summary>
/// Maps the colour keys of the Nickelony controls (QuickPick, TreeList, MessageBox, Modal, Dialogs, FindBar, the language feature popups, the Markdown
/// renderer, the change review panel and the docking presenter) onto the DarkUI palette, so every Nickelony control follows the DarkUI
/// theme (Dark, Black, Light, Classic and a theme of the user).
/// </summary>
/// <remarks>
/// <para>
/// It is a contributor of <see cref="AppThemeService"/> (see <see cref="ContributorOrder"/>): it writes into the palette dictionary that
/// the service is about to swap in, so a theme switch stays one replace of the palette and nothing is merged into the application
/// resources afterwards. There are two layers, and the second wins. The first is the theme file of each package that matches the kind of
/// the theme (<c>Dark.xaml</c> for a dark theme, <c>Light.xaml</c> for the others): without it a key that nothing maps falls back to the
/// Light values that <c>Generic.xaml</c> of the package merges, which is black text on a dark popup. The second is one resource dictionary
/// of brushes that read palette tokens through <c>DynamicResource</c>, and no colour is fixed in it.
/// </para>
/// <para>
/// A brush that was merged once is not re-evaluated when the palette dictionaries are swapped, so every apply merges fresh copies of
/// all of it (the theme files of the packages and the mapping), as the dialogs bridge does. The editor colours (<c>EditorColorsContributor</c>,
/// order 300) are own keys of the same dictionary, so they outrank both layers; a key that the theme does not describe keeps the value
/// that the bridge gives it.
/// </para>
/// <para>
/// Call <see cref="EnsureRegistered"/> on the UI thread after the application and the DarkUI templates exist, before the first Nickelony
/// control is created.
/// </para>
/// </remarks>
public sealed class NickelonyThemeBridge : IThemeContributor
{
    /// <summary>The order of the bridge among the contributors: after the dialogs bridge (100), so it outranks it, and before the editor colours (300), which outrank it.</summary>
    public const int ContributorOrder = 200;

    private static readonly ConditionalWeakTable<AppThemeService, NickelonyThemeBridge> s_registered = new();
    private static readonly object s_registrationGate = new();

    private NickelonyThemeBridge()
    {
    }

    /// <summary>Gets the location of the dictionary that holds the mapping.</summary>
    public static Uri DictionaryUri { get; } = new("pack://application:,,,/TombLib.Workbench.Wpf;component/Theming/NickelonyThemeBridge.xaml", UriKind.Absolute);

    /// <inheritdoc />
    public int Order
        => ContributorOrder;

    /// <summary>
    /// Registers the bridge as a contributor of the service, once: the call is idempotent for a service, so every window of an application and
    /// every studio may ask for it. The service applies the theme again when it registers the bridge, so the keys are there at once.
    /// </summary>
    /// <param name="themes">The theme service of the application.</param>
    public static void EnsureRegistered(AppThemeService themes)
    {
        ArgumentNullException.ThrowIfNull(themes);

        lock (s_registrationGate)
        {
            if (s_registered.TryGetValue(themes, out _))
                return;

            var bridge = new NickelonyThemeBridge();

            _ = themes.AddContributor(bridge);
            s_registered.Add(themes, bridge);
        }
    }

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

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">There is no <see cref="Application"/>.</exception>
    public void Contribute(ThemeContribution contribution)
    {
        Application application = Application.Current
            ?? throw new InvalidOperationException("The theme bridge needs Application.Current. Call it after the WPF application and the DarkUI theme exist.");

        var merged = contribution.Resources.MergedDictionaries;

        // The files of the packages come first, so the bridge outranks them.
        foreach (Uri uri in GetPackageThemeUris(contribution.Definition))
        {
            // The files of Dialogs and Modal are merged before this by the dialogs bridge, when the application registered it.
            if (!HasSource(merged, uri))
                merged.Add(new ResourceDictionary { Source = uri });
        }

        var bridge = new ResourceDictionary { Source = DictionaryUri };

        merged.Add(bridge);

        MapFindBarStyles(application, bridge);
        MapDockMenuButtonStyle(application, bridge);
        MapCornerRadii(application, bridge);
        MapTreeListExpander(application, bridge);

        // The colour keys and the window style of Modal and Dialogs are defined once, by the dialogs bridge of TombLib.WPF. They are merged here as well, after the files of the packages
        // (the message box defines the same keys, and the one merged last wins), as a fresh copy on each apply.
        var dialogs = new ResourceDictionary { Source = DialogsThemeBridge.DictionaryUri };

        merged.Add(dialogs);

        DialogsThemeBridge.MapModalWindowStyle(application, dialogs);
    }

    /// <summary>
    /// Gives the primitives of the find bar of the editor the DarkUI styles that the rest of the suite uses, through the style keys of the package: the flat icon button
    /// for the buttons and for the arrow of the split button, the flat toolbar switch, the transparent text box that sits inside the frame of the bar, and the combo box.
    /// The package draws the primitives square, and so do these styles, so the bar has no rounded corner of its own.
    /// </summary>
    /// <param name="application">The application whose resources hold the styles of DarkUI.</param>
    /// <param name="target">The dictionary that receives the styles; it is a fresh copy for each apply.</param>
    private static void MapFindBarStyles(Application application, ResourceDictionary target)
    {
        Map(application, target, EditorResourceKeys.FindBarButtonStyle, typeof(Button), "ButtonFlatIconOnly");
        Map(application, target, EditorResourceKeys.FindBarSplitButtonStyle, typeof(Button), "ButtonFlatIconOnly");
        Map(application, target, EditorResourceKeys.FindBarToggleButtonStyle, typeof(ToggleButton), ToolBar.ToggleButtonStyleKey);
        Map(application, target, EditorResourceKeys.FindBarInputStyle, typeof(TextBox), "FlatDarkTextBox");
        Map(application, target, EditorResourceKeys.FindBarComboBoxStyle, typeof(ComboBox), typeof(ComboBox));
    }

    /// <summary>
    /// Gives the button that lists the tabs of a docking pane the toggle button style of the DarkUI tool bar, which is what the pane template used before the style key existed. A host style
    /// under the key reaches the open panes, so the button follows the DarkUI style on every apply.
    /// </summary>
    /// <param name="application">The application whose resources hold the styles of DarkUI.</param>
    /// <param name="target">The dictionary that receives the style; it is a fresh copy for each apply.</param>
    private static void MapDockMenuButtonStyle(Application application, ResourceDictionary target)
        => Map(application, target, EditorAvalonDockResourceKeys.EditorAvalonDockPresenterMenuButtonStyle, typeof(ToggleButton), ToolBar.ToggleButtonStyleKey);

    /// <summary>
    /// Gives the corners of the Nickelony controls the radii of the DarkUI metrics: the thumb of the scroll bar of the editor takes the radius of the DarkUI scroll thumbs, and the buttons of the
    /// change review panel take the radius of the DarkUI controls. A radius is not a brush, so the mapping reads the metric of the application on each apply and writes its value. The selection
    /// of the editor is drawn square (a radius of 0.0, which is a number and not a corner radius), as the selections of the DarkUI lists are.
    /// </summary>
    /// <param name="application">The application whose resources hold the metrics of DarkUI.</param>
    /// <param name="target">The dictionary that receives the radii; it is a fresh copy for each apply.</param>
    private static void MapCornerRadii(Application application, ResourceDictionary target)
    {
        MapRadius(application, target, EditorResourceKeys.EditorSurfaceScrollBarThumbCornerRadius, "Metric_CornerRadius_ScrollThumb");
        MapRadius(application, target, DocumentViewsResourceKeys.ChangeReviewPanelButtonCornerRadius, "Metric_CornerRadius_Control");

        target[EditorResourceKeys.EditorSurfaceSelectionRadius] = 0.0;
    }

    /// <summary>
    /// Gives the expander of the tree list (the file explorer, the outline, the results) the chevron that the section headers, the DarkUI tree view and the folding margin draw, so every
    /// tree of the suite opens with one shape. The package draws it as a stroked path in an 8 by 8 box and turns it a quarter when the row is open.
    /// </summary>
    /// <param name="application">The application whose resources hold the path definitions of DarkUI.</param>
    /// <param name="target">The dictionary that receives the geometry; it is a fresh copy for each apply.</param>
    private static void MapTreeListExpander(Application application, ResourceDictionary target)
    {
        if (application.TryFindResource("ChevronRight") is Geometry chevron)
            target[TreeListResourceKeys.TreeListRowElementExpanderGeometry] = chevron;
    }

    // A style of DarkUI that the application does not hold leaves the key to the default style of the package.
    private static void Map(Application application, ResourceDictionary target, object key, Type targetType, object darkUiKey)
    {
        if (application.TryFindResource(darkUiKey) is Style darkUi)
            target[key] = new Style(targetType, darkUi);
    }

    // A metric that the application does not hold leaves the key to the default of the package.
    private static void MapRadius(Application application, ResourceDictionary target, object key, string metric)
    {
        if (application.TryFindResource(metric) is CornerRadius radius)
            target[key] = radius;
    }

    private static bool HasSource(IEnumerable<ResourceDictionary> dictionaries, Uri uri)
    {
        foreach (ResourceDictionary dictionary in dictionaries)
        {
            if (dictionary.Source == uri)
                return true;
        }

        return false;
    }
}
