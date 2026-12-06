using System.Windows.Controls;

namespace TombLib.WPF.Theming;

/// <summary>
/// The theme picker: the themes in a combo box, the commands to open and to read the themes folder, the problems of the theme files, and the scope note.
/// Its data context is a <see cref="ThemePickerViewModel"/>.
/// </summary>
public partial class ThemePickerView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ThemePickerView"/> class.
    /// </summary>
    public ThemePickerView()
        => InitializeComponent();
}
