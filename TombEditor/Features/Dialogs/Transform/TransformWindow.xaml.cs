#nullable enable

using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.Transform;

public partial class TransformWindow : DialogView
{
    public TransformWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => WindowConfiguration.ConfigureWindow(this, Editor.Instance.Configuration, "FormTransform");
    }
}
