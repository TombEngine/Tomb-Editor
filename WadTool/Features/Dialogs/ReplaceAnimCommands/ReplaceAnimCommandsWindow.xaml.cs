#nullable enable

using TombLib.WPF.Dialogs;
using TombLib.Wad;
using TombLib.WPF;

namespace WadTool.Features.Dialogs.ReplaceAnimCommands;

/// <summary>
/// Find &amp; replace window for anim commands, using two <see cref="AnimCommandEditor"/> controls.
/// </summary>
public partial class ReplaceAnimCommandsWindow : DialogView
{
    private readonly AnimCommandEditor _aceFind;
    private readonly AnimCommandEditor _aceReplace;

    public ReplaceAnimCommandsWindow()
    {
        InitializeComponent();

        _aceFind = findCommandEditor;
        _aceReplace = replaceCommandEditor;

        DataContextChanged += (_, _) => AttachViewModel();

        // The key FormReplaceAnimCommands (the Window_FormReplaceAnimCommands_* slots) is kept so the placement
        // stored in existing user configs still applies.
        Loaded += (_, _) =>
        {
            if (DataContext is ReplaceAnimCommandsWindowViewModel vm)
                WindowConfiguration.ConfigureWindow(this, vm.Editor.Tool.Configuration, key: "FormReplaceAnimCommands");
        };

        // The hosted editors can preview sounds (PlaySound anim command); stop any sample
        // still playing when the window closes.
        Closed += (_, _) => WadSoundPlayer.StopSample();
    }

    private void AttachViewModel()
    {
        if (DataContext is not ReplaceAnimCommandsWindowViewModel vm)
            return;

        _aceFind.Initialize(vm.Editor, true);
        _aceReplace.Initialize(vm.Editor, true);

        // The hosted editors mutate these command instances in place, so the view model always
        // sees their current state without extra event wiring.
        _aceFind.Command = vm.FindAnimCommand;
        _aceReplace.Command = vm.ReplaceWithAnimCommand;
    }
}
