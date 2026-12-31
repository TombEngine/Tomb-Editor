#nullable enable

using System.Windows.Controls;
using TombLib.WPF.Input;

namespace WadTool.Features.DockableViews.AnimationEditor;

/// <summary>Dockable TransformPanel of the Animation Editor.</summary>
public partial class TransformPanel : UserControl
{
    public TransformPanel()
    {
        InitializeComponent();
        TypedNumber.CommitWithoutKeyboard(this);
    }
}
