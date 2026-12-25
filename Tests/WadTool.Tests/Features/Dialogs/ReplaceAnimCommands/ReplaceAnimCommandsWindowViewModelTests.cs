using TestSupport;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Services;
using WadTool.Features.Dialogs.ReplaceAnimCommands;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Features.Dialogs.ReplaceAnimCommands;

/// <summary>What the dialog that finds and replaces anim commands says about its work.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ReplaceAnimCommandsWindowViewModelTests
{
    [TestMethod]
    [DataRow(false, "Replacement finished. Made 3 replacements in 2 animations.")]
    [DataRow(true, "Deleted 3 animcommands in 2 animations.")]
    public void TheStatus_CountsEachAnimationOnce(bool delete, string expected)
    {
        _ = AppLocalization.Instance.LoadLanguage("en");

        using var scope = new ToolScope { Wads = { Destination = WadFixture.Create() } };
        var editor = scope.EditAnimations(new WadMoveableId(35));
        var searched = new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter2 = 4321 };

        foreach (int animation in new[] { 1, 1, 2 })
            editor.Animations[animation].WadAnimation.AnimCommands.Add(searched.Clone());

        var viewModel = new ReplaceAnimCommandsWindowViewModel(editor, searched.Clone(), new LocalizationService());

        viewModel.FindCommand.Execute(null);
        viewModel.SelectAllCommand.Execute(null);

        if (delete)
            viewModel.DeleteCommand.Execute(null);
        else
            viewModel.ReplaceCommand.Execute(null);

        Assert.AreEqual(expected, viewModel.StatusText);
    }
}
