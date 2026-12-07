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
    /// Initializes a new instance of the <see cref="ThemePickerView"/> class.
    /// </summary>
    public ThemePickerView()
        => InitializeComponent();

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

    private static void OnControlIndentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((ThemePickerView)d).ControlsPanel.Margin = new Thickness((double)e.NewValue, 0.0, 0.0, 0.0);

    private static void OnLayoutChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((ThemePickerView)d).ApplyLayout((ThemePickerLayout)e.NewValue);

    // The list takes the height that is left above the buttons and the problems; the combo box keeps its own height.
    private void ApplyLayout(ThemePickerLayout layout)
    {
        bool isList = layout == ThemePickerLayout.List;
        GridLength height = isList ? new GridLength(1.0, GridUnitType.Star) : GridLength.Auto;

        ThemesCombo.Visibility = isList ? Visibility.Collapsed : Visibility.Visible;
        ThemesList.Visibility = isList ? Visibility.Visible : Visibility.Collapsed;

        ControlsRow.Height = height;
        ThemesRow.Height = height;
    }
}
