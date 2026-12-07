using System.Windows;
using System.Windows.Controls;

namespace TombLib.WPF.Theming;

/// <summary>
/// The theme picker: the themes in a combo box, the buttons to open and to read the themes folder, the problems of the theme files, and the scope note.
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
    /// Initializes a new instance of the <see cref="ThemePickerView"/> class.
    /// </summary>
    public ThemePickerView()
        => InitializeComponent();

    /// <summary>
    /// Gets or sets the space to the left of the combo box and the buttons. A host that puts its own label in the column to the left of the picker sets the width of that column here,
    /// so that the controls sit in the value column while the list of problems below them uses the whole width.
    /// </summary>
    public double ControlIndent
    {
        get => (double)GetValue(ControlIndentProperty);
        set => SetValue(ControlIndentProperty, value);
    }

    private static void OnControlIndentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((ThemePickerView)d).ControlsStack.Margin = new Thickness((double)e.NewValue, 0.0, 0.0, 0.0);
}
