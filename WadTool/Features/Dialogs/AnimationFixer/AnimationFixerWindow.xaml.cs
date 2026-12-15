#nullable enable

using TombLib.WPF;
using TombLib.WPF.Dialogs;

namespace WadTool.Features.Dialogs.AnimationFixer;

public partial class AnimationFixerWindow : DialogView
{
    public AnimationFixerWindow()
    {
        InitializeComponent();

        // The key FormAnimationFixer is kept so the window placement stored in existing user configs still applies.
        Loaded += (_, _) =>
        {
            if (DataContext is AnimationFixerWindowViewModel viewModel)
                WindowConfiguration.ConfigureWindow(this, viewModel.Configuration, key: "FormAnimationFixer");
        };
    }
}
