#nullable enable

using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace WadTool.Features.Dialogs.AnimationFixer;

public partial class AnimationFixerWindow : DialogView
{
    public AnimationFixerWindow()
    {
        InitializeComponent();

        // Reuses the legacy Window_FormAnimationFixer_* config slots so existing user configs keep applying.
        Loaded += (_, _) =>
        {
            if (DataContext is AnimationFixerWindowViewModel viewModel)
                WindowConfiguration.ConfigureWindow(this, viewModel.Configuration, key: "FormAnimationFixer");
        };
    }
}
