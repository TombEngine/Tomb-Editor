#nullable enable

using System.Windows.Controls;

namespace WadTool.Controls;

/// <summary>The Undo and Redo buttons of an editor without a toolbar. Its data context is the <see cref="WadTool.Editors.EditorHistory"/> of the editor.</summary>
public partial class UndoButtons : UserControl
{
    /// <summary>Initializes a new instance of the <see cref="UndoButtons"/> class.</summary>
    public UndoButtons()
        => InitializeComponent();
}
