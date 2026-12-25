#nullable enable

using TombLib.WPF.Dialogs;

namespace WadTool.Features.Dialogs.ResizeModel;

/// <summary>The window of <see cref="ResizeModelWindowViewModel"/>.</summary>
public partial class ResizeModelWindow : DialogView
{
    /// <summary>Initializes a new instance of the <see cref="ResizeModelWindow"/> class.</summary>
    public ResizeModelWindow()
    {
        InitializeComponent();
        TombLib.WPF.Input.TypedNumber.CommitWithoutKeyboard(this);
    }
}
