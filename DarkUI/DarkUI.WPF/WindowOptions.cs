using System.Windows;
using System.Windows.Media;

namespace DarkUI.WPF;

/// <summary>Per-window options of the dark window style.</summary>
public static class WindowOptions
{
    public static readonly DependencyProperty ShowMinMaxButtonsProperty = DependencyProperty.RegisterAttached(
        "ShowMinMaxButtons", typeof(bool), typeof(WindowOptions), new FrameworkPropertyMetadata(true));

    /// <summary>Gets whether the title bar shows the minimize and maximize buttons (a resizable dialog may show only the close button).</summary>
    public static bool GetShowMinMaxButtons(DependencyObject obj) => (bool)obj.GetValue(ShowMinMaxButtonsProperty);

    public static void SetShowMinMaxButtons(DependencyObject obj, bool value) => obj.SetValue(ShowMinMaxButtonsProperty, value);

    public static readonly DependencyProperty TitleBarContentProperty = DependencyProperty.RegisterAttached(
        "TitleBarContent", typeof(object), typeof(WindowOptions), new FrameworkPropertyMetadata(null, OnTitleBarContentChanged));

    public static readonly DependencyProperty TitleBarHeightProperty = DependencyProperty.RegisterAttached(
        "TitleBarHeight", typeof(double), typeof(WindowOptions), new FrameworkPropertyMetadata(Defaults.TitleBar_Height));

    private static readonly DependencyPropertyKey HasTitleBarContentPropertyKey = DependencyProperty.RegisterAttachedReadOnly(
        "HasTitleBarContent", typeof(bool), typeof(WindowOptions), new FrameworkPropertyMetadata(false));

    public static readonly DependencyProperty HasTitleBarContentProperty = HasTitleBarContentPropertyKey.DependencyProperty;

    /// <summary>
    /// Gets the content that fills the title bar in place of the window icon and the title text. The content spans the whole width of the bar and the caption buttons (minimize, maximize and
    /// close) sit on top of it at the right edge (<see cref="Defaults.TitleBar_ButtonsWidth"/> wide), so the content leaves that room itself. The empty parts of the content still drag the window;
    /// an element that takes clicks sets <c>WindowChrome.IsHitTestVisibleInChrome</c> to <see langword="true"/>.
    /// </summary>
    public static object? GetTitleBarContent(DependencyObject obj) => obj.GetValue(TitleBarContentProperty);

    public static void SetTitleBarContent(DependencyObject obj, object? value) => obj.SetValue(TitleBarContentProperty, value);

    /// <summary>Gets the height of the title bar. A window that changes it also sets the <c>CaptionHeight</c> of its <c>WindowChrome</c> to this height minus 5, as the style does.</summary>
    public static double GetTitleBarHeight(DependencyObject obj) => (double)obj.GetValue(TitleBarHeightProperty);

    public static void SetTitleBarHeight(DependencyObject obj, double value) => obj.SetValue(TitleBarHeightProperty, value);

    /// <summary>Gets whether the window has content in its title bar (<see cref="TitleBarContentProperty"/>).</summary>
    public static bool GetHasTitleBarContent(DependencyObject obj) => (bool)obj.GetValue(HasTitleBarContentProperty);

    /// <summary>Identifies the <c>TitleBarForeground</c> attached property. It is set on the title bar of the window style and inherited by everything in the bar.</summary>
    public static readonly DependencyProperty TitleBarForegroundProperty = DependencyProperty.RegisterAttached(
        "TitleBarForeground", typeof(Brush), typeof(WindowOptions), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.Inherits));

    /// <summary>
    /// Gets the foreground of the title bar: the foreground that goes with the title bar background (<c>titleBar.activeForeground</c> of an active window, <c>titleBar.inactiveForeground</c> of
    /// the others). The title, the caption buttons and a content of the title bar (<see cref="TitleBarContentProperty"/>) read it where they draw text or glyphs on the bar, because the
    /// bar is not the surface of the window and a theme can draw them in unrelated colors. It is <see langword="null"/> outside a title bar.
    /// </summary>
    public static Brush? GetTitleBarForeground(DependencyObject obj) => (Brush?)obj.GetValue(TitleBarForegroundProperty);

    public static void SetTitleBarForeground(DependencyObject obj, Brush? value) => obj.SetValue(TitleBarForegroundProperty, value);

    private static void OnTitleBarContentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => d.SetValue(HasTitleBarContentPropertyKey, e.NewValue is not null);
}
