using System.Windows;
using System.Windows.Controls;

namespace TombLib.WPF.Theming;

/// <summary>
/// The theme picker: the themes in a combo box or a list, the buttons to open and to read the themes folder, the problems of the theme files, and the scope note.
/// Its data context is a <see cref="ThemePickerViewModel"/>.
/// </summary>
public partial class ThemePickerView : UserControl
{
    /// <summary>
    /// Identifies the <see cref="ControlIndent"/> dependency property.
    /// </summary>
    public static readonly DependencyProperty ControlIndentProperty = DependencyProperty.Register(
        nameof(ControlIndent),
        typeof(double),
        typeof(ThemePickerView),
        new PropertyMetadata(0.0, OnControlIndentChanged));

    /// <summary>
    /// Identifies the <see cref="Layout"/> dependency property.
    /// </summary>
    public static readonly DependencyProperty LayoutProperty = DependencyProperty.Register(
        nameof(Layout),
        typeof(ThemePickerLayout),
        typeof(ThemePickerView),
        new PropertyMetadata(ThemePickerLayout.Compact, OnLayoutChanged));

    /// <summary>
    /// Identifies the <see cref="SideContent"/> dependency property.
    /// </summary>
    public static readonly DependencyProperty SideContentProperty = DependencyProperty.Register(
        nameof(SideContent),
        typeof(object),
        typeof(ThemePickerView),
        new PropertyMetadata(null, OnSideContentChanged));

    /// <summary>
    /// Identifies the <see cref="ListWidth"/> dependency property.
    /// </summary>
    public static readonly DependencyProperty ListWidthProperty = DependencyProperty.Register(
        nameof(ListWidth),
        typeof(double),
        typeof(ThemePickerView),
        new PropertyMetadata(240.0, OnSideContentChanged));

    /// <summary>
    /// Initializes a new instance of the <see cref="ThemePickerView"/> class.
    /// </summary>
    public ThemePickerView()
    {
        InitializeComponent();
        ApplyLayout(Layout);
    }

    /// <summary>
    /// Gets or sets the space to the left of the themes and the buttons. A host that puts its own label in the column to the left of the picker sets the width of that column here,
    /// so that the controls sit in the value column while the list of problems below them uses the whole width.
    /// </summary>
    public double ControlIndent
    {
        get => (double)GetValue(ControlIndentProperty);
        set => SetValue(ControlIndentProperty, value);
    }

    /// <summary>
    /// Gets or sets how the themes are shown: a combo box (<see cref="ThemePickerLayout.Compact"/>, the default) or a list that fills the height the host gives the picker
    /// (<see cref="ThemePickerLayout.List"/>). Both show the same lines and groups and select through the same view model.
    /// </summary>
    public ThemePickerLayout Layout
    {
        get => (ThemePickerLayout)GetValue(LayoutProperty);
        set => SetValue(LayoutProperty, value);
    }

    /// <summary>
    /// Gets or sets what the <see cref="ThemePickerLayout.List"/> layout shows to the right of the list, as tall as the list, such as previews of the selected theme;
    /// <see langword="null"/> (the default) lets the list use the whole width. The compact layout does not show it.
    /// </summary>
    public object? SideContent
    {
        get => GetValue(SideContentProperty);
        set => SetValue(SideContentProperty, value);
    }

    /// <summary>
    /// Gets or sets the width of the list when <see cref="SideContent"/> is beside it. The default is 240.
    /// </summary>
    public double ListWidth
    {
        get => (double)GetValue(ListWidthProperty);
        set => SetValue(ListWidthProperty, value);
    }

    private static void OnSideContentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var view = (ThemePickerView)d;

        view.ApplyLayout(view.Layout);
    }

    private static void OnControlIndentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((ThemePickerView)d).ControlsPanel.Margin = new Thickness((double)e.NewValue, 0.0, 0.0, 0.0);

    private static void OnLayoutChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((ThemePickerView)d).ApplyLayout((ThemePickerLayout)e.NewValue);

    // The list takes the height that is left above the buttons and the problems; the combo box keeps its own height. The side content, when there is one, takes the
    // width that the list leaves.
    private void ApplyLayout(ThemePickerLayout layout)
    {
        bool isList = layout == ThemePickerLayout.List;
        bool hasSide = isList && SideContent is not null;
        GridLength height = isList ? new GridLength(1.0, GridUnitType.Star) : GridLength.Auto;

        ThemesCombo.Visibility = isList ? Visibility.Collapsed : Visibility.Visible;
        ThemesList.Visibility = isList ? Visibility.Visible : Visibility.Collapsed;

        ControlsRow.Height = height;
        ThemesRow.Height = height;

        SidePresenter.Content = hasSide ? SideContent : null;
        SidePresenter.Visibility = hasSide ? Visibility.Visible : Visibility.Collapsed;
        ThemesColumn.Width = hasSide ? new GridLength(ListWidth) : new GridLength(1.0, GridUnitType.Star);
        SideColumn.Width = hasSide ? new GridLength(1.0, GridUnitType.Star) : GridLength.Auto;
    }
}
