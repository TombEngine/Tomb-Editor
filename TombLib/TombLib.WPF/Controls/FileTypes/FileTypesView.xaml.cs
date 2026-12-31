using System.Windows.Controls;

namespace TombLib.WPF.Controls.FileTypes;

/// <summary>
/// The page "File types" of the options of every tool of the suite. Its data context is a <see cref="FileTypesViewModel"/>.
/// </summary>
public partial class FileTypesView : UserControl
{
    /// <summary>
    /// Initializes a new instance of the <see cref="FileTypesView"/> class.
    /// </summary>
    public FileTypesView()
        => InitializeComponent();
}
