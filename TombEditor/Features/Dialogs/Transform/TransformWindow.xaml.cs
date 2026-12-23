#nullable enable

using TombEditor.Settings;
using TombLib.WPF.Dialogs;

namespace TombEditor.Features.Dialogs.Transform;

public partial class TransformWindow : DialogView
{
    public TransformWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => SettingsWindowPlacementStore.Remember(this, Editor.Instance.Settings, "Transform");
    }
}
