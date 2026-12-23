#nullable enable

using System.Windows.Controls;
using System.Windows.Input;
using TombLib.WPF.Input;

namespace WadTool.Features.DockableViews.AnimationEditor;

/// <summary>Dockable bounding box editor of the Animation Editor.</summary>
public partial class BoundingBoxPanel : UserControl
{
    public BoundingBoxPanel()
    {
        InitializeComponent();

        TypedNumber.CommitWithoutKeyboard(this);
        AddHandler(Keyboard.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnParameterLostFocus), true);
    }

    private void OnParameterLostFocus(object sender, KeyboardFocusChangedEventArgs e) => PanelHelper.ResetUndoCoalescing(this);
}
