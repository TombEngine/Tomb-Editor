using TombEditor.Features.Dialogs.FootStepSounds;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Tests.Features.Dialogs.FootStepSounds;

/// <summary>
/// The Texture sounds window changes the squares of the live texture, and the changes of one opening are one undo step, pushed when the window closes and only
/// when they changed anything.
/// </summary>
[TestClass]
[DoNotParallelize]
public class FootStepSoundsWindowViewModelTests
{
    [TestMethod]
    public void TheSoundsAssignedWhileTheWindowIsOpenAreOneStepNamedAfterTheWindow_ThatUndoesAndRedoesThemAll()
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create();
        LevelTexture texture = TextureSquares.Add(workspace);
        TextureFootStep.Type initial = texture.GetFootStepSound(0, 0);
        var viewModel = workspace.MakeWindow<FootStepSoundsWindowViewModel>(texture);

        Assign(viewModel, TextureSquares.Select(texture, 0, 0, 2, 2), TextureFootStep.Type.Grass);

        Assert.AreEqual(TextureFootStep.Type.Grass, texture.GetFootStepSound(1, 1), "The level shows a sound at once.");

        Assign(viewModel, TextureSquares.Select(texture, 2, 2, 4, 4), TextureFootStep.Type.Water);
        viewModel.ConfirmCommand.Execute(null);
        viewModel.OnClosed();

        Assert.IsFalse(string.IsNullOrEmpty(viewModel.Title));
        Assert.AreEqual(viewModel.Title, workspace.Undo.Bridge.NextUndoDescription);

        workspace.Undo.Undo();

        Assert.AreEqual(initial, texture.GetFootStepSound(1, 1));
        Assert.AreEqual(initial, texture.GetFootStepSound(3, 3));
        Assert.IsFalse(workspace.Undo.UndoPossible, "The window made one step.");

        workspace.Undo.Redo();

        Assert.AreEqual(TextureFootStep.Type.Grass, texture.GetFootStepSound(1, 1));
        Assert.AreEqual(TextureFootStep.Type.Water, texture.GetFootStepSound(3, 3));
    }

    [TestMethod]
    public void ASecondOpeningIsAStepOfItsOwn_AndLeavesTheSquaresOfTheFirstStepAlone()
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create();
        LevelTexture texture = TextureSquares.Add(workspace);
        TextureFootStep.Type initial = texture.GetFootStepSound(0, 0);

        var first = workspace.MakeWindow<FootStepSoundsWindowViewModel>(texture);

        Assign(first, TextureSquares.Select(texture, 0, 0, 1, 1), TextureFootStep.Type.Grass);
        first.OnClosed();

        var second = workspace.MakeWindow<FootStepSoundsWindowViewModel>(texture);

        Assign(second, TextureSquares.Select(texture, 0, 0, 1, 1), TextureFootStep.Type.Snow);
        second.OnClosed();

        workspace.Undo.Undo();

        Assert.AreEqual(TextureFootStep.Type.Grass, texture.GetFootStepSound(0, 0), "The second window changed copies of the squares that the first step applied.");

        workspace.Undo.Undo();

        Assert.AreEqual(initial, texture.GetFootStepSound(0, 0));
    }

    [TestMethod]
    public void ClosingTheWindowWithoutAChangeMakesNoStep()
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create();
        LevelTexture texture = TextureSquares.Add(workspace);

        workspace.MakeWindow<FootStepSoundsWindowViewModel>(texture).OnClosed();

        var unchanged = workspace.MakeWindow<FootStepSoundsWindowViewModel>(texture);

        Assign(unchanged, TextureSquares.Select(texture, 0, 0, 1, 1), texture.GetFootStepSound(0, 0));
        unchanged.OnClosed();

        Assert.IsFalse(workspace.Undo.UndoPossible);
    }

    private static void Assign(FootStepSoundsWindowViewModel viewModel, TextureArea squares, TextureFootStep.Type sound)
    {
        viewModel.SelectedSoundIndex = (int)sound;
        viewModel.MapSelectionProvider = () => squares;
        viewModel.AssignSoundCommand.Execute(null);
    }
}
