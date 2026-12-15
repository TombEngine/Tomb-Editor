#nullable enable

using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace WadTool.Features.Dialogs.AnimationFixer;

public partial class AnimationFixerWindow : DialogView
{
    public AnimationFixerWindow()
    {
        InitializeComponent();

        // The Window_FormAnimationFixer_* config slots keep the placement that existing user configs hold.
        Loaded += (_, _) =>
        {
            if (DataContext is AnimationFixerWindowViewModel viewModel)
                WindowConfiguration.ConfigureWindow(this, viewModel.Configuration, key: "FormAnimationFixer");
        };
    }
}
