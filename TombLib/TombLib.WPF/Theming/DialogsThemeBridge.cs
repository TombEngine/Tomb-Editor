using DarkUI.WPF.Theming;
using Nickelony.Toolkit.ColorPicker.Wpf;
using Nickelony.Toolkit.Dialogs.Wpf;
using Nickelony.Toolkit.Modal.Wpf;
using System;
using System.Windows;
using TombLib.Theming.Wpf;

namespace TombLib.WPF.Theming;

/// <summary>
/// Gives the window and the frame of the dialogs (Modal and Dialogs of the Nickelony toolkit), and the colour picker of the Toolkit that the colour dialog
/// hosts, the DarkUI look: the window style of DarkUI, and the colours of the palette.
/// </summary>
/// <remarks>
/// <para>
/// The theme file of each package that matches the palette comes first (Dark for the dark palettes, Light for the others), and one dictionary of
/// brushes that read palette tokens comes after it. A brush that was merged once is not re-evaluated when the palette is swapped, so the bridge
/// merges fresh copies on every apply, into the dictionary that <see cref="AppThemeService"/> is about to swap in: a theme switch stays one
/// replace and nothing is merged into the application resources afterwards.
/// </para>
/// <para>Register it with <see cref="AppThemeService.AddContributor"/> after the application and the DarkUI templates exist, before the first dialog is shown.</para>
/// </remarks>
public sealed class DialogsThemeBridge : IThemeContributor
{
    /// <summary>The order of the bridge among the contributors: it comes first, so the bridge of the Workbench (200) and the editor colours (300) outrank it.</summary>
    public const int ContributorOrder = 100;

    // The key of the DarkUI window style (DarkUI.WPF Window.xaml).
    private const string WindowStyleKey = "CustomWindowStyle";

    /// <summary>
    /// Gets the location of the dictionary that maps the colour keys of Modal and Dialogs onto the palette. It is the one definition of the mapping: the bridge of the Workbench merges the
    /// same file after the theme files of the other packages, because some of them (the message box) define the same keys and the one merged last wins.
    /// </summary>
    public static Uri DictionaryUri { get; } = new("pack://application:,,,/TombLib.WPF;component/Theming/DialogsThemeBridge.xaml", UriKind.Absolute);

    /// <summary>
    /// Gets the location of the dictionary that maps the colour keys of the colour picker of the Toolkit onto the palette
    /// (<c>ToolkitColorPickerStyle.xaml</c>). The keys that it leaves to the package are read from the Dark or Light file of the package, which the bridge merges first.
    /// </summary>
    public static Uri ColorPickerDictionaryUri { get; } = new("pack://application:,,,/TombLib.WPF;component/Theming/ToolkitColorPickerStyle.xaml", UriKind.Absolute);

    /// <inheritdoc />
    public int Order
        => ContributorOrder;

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

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">There is no <see cref="Application"/>.</exception>
    public void Contribute(ThemeContribution contribution)
    {
        Application application = Application.Current
            ?? throw new InvalidOperationException("The dialogs bridge needs Application.Current. Call it after the WPF application and the DarkUI theme exist.");

        bool isDark = contribution.Definition.IsDark;
        var merged = contribution.Resources.MergedDictionaries;

        merged.Add(new ResourceDictionary { Source = isDark ? DialogsResourceKeys.DarkThemeUri : DialogsResourceKeys.LightThemeUri });
        merged.Add(new ResourceDictionary { Source = isDark ? ModalResourceKeys.DarkThemeUri : ModalResourceKeys.LightThemeUri });
        merged.Add(new ResourceDictionary { Source = isDark ? ColorPickerResourceKeys.DarkThemeUri : ColorPickerResourceKeys.LightThemeUri });

        var bridge = new ResourceDictionary { Source = DictionaryUri };

        merged.Add(bridge);
        merged.Add(new ResourceDictionary { Source = ColorPickerDictionaryUri });

        MapModalWindowStyle(application, bridge);
    }
}
