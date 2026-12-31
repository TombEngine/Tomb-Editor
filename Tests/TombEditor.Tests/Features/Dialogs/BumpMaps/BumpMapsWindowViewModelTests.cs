using TombEditor.Features.Dialogs.BumpMaps;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Tests.Features.Dialogs.BumpMaps;

/// <summary>
/// The Bump maps window changes the squares and the custom bump file of the live texture, and the changes of one opening are one undo step, pushed when the window
/// closes and only when they changed anything.
/// </summary>
[TestClass]
[DoNotParallelize]
public class BumpMapsWindowViewModelTests
{
    [TestMethod]
    public void RemovingTheCustomFileAndAssigningLevelsIsOneStepNamedAfterTheWindow_ThatUndoesAndRedoesBoth()
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create();
        LevelTexture texture = TextureSquares.Add(workspace);

        texture.BumpPath = "bump.png";

        var viewModel = workspace.MakeWindow<BumpMapsWindowViewModel>(texture);

        viewModel.ToggleCustomFileCommand.Execute(null);

        Assert.IsFalse(viewModel.IsCustomMapped, "The custom file is removed without a file dialog.");

        viewModel.SelectedLevel = BumpMappingLevel.Level2;
        viewModel.MapSelectionProvider = () => TextureSquares.Select(texture, 1, 1, 3, 3);
        viewModel.AssignBumpMapCommand.Execute(null);

        Assert.AreEqual(BumpMappingLevel.Level2, texture.GetBumpMapLevel(2, 2), "The level shows a bump level at once.");

        viewModel.ConfirmCommand.Execute(null);
        viewModel.OnClosed();

        Assert.IsFalse(string.IsNullOrEmpty(viewModel.Title));
        Assert.AreEqual(viewModel.Title, workspace.Undo.Bridge.NextUndoDescription);

        workspace.Undo.Undo();

        Assert.AreEqual("bump.png", texture.BumpPath);
        Assert.AreEqual(BumpMappingLevel.None, texture.GetBumpMapLevel(2, 2));
        Assert.IsFalse(workspace.Undo.UndoPossible, "The window made one step.");

        workspace.Undo.Redo();

        Assert.IsTrue(string.IsNullOrEmpty(texture.BumpPath));
        Assert.AreEqual(BumpMappingLevel.Level2, texture.GetBumpMapLevel(1, 1));
    }

    [TestMethod]
    public void RemovingTheCustomFileLeavesTheLevelUnsaved()
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create();
        LevelTexture texture = TextureSquares.Add(workspace);

        texture.BumpPath = "bump.png";
        workspace.Document.MarkSaved();

        workspace.MakeWindow<BumpMapsWindowViewModel>(texture).ToggleCustomFileCommand.Execute(null);

        Assert.IsTrue(workspace.Document.HasUnsavedChanges);
    }

    [TestMethod]
    public void ClosingTheWindowWithoutAChangeMakesNoStep()
    {
        using var services = new DialogServiceScope();
        using var workspace = Workspace.Create();
        LevelTexture texture = TextureSquares.Add(workspace);
        var viewModel = workspace.MakeWindow<BumpMapsWindowViewModel>(texture);

        viewModel.SelectedLevel = BumpMappingLevel.None;
        viewModel.MapSelectionProvider = () => TextureSquares.Select(texture, 0, 0, 4, 4);

        viewModel.AssignBumpMapCommand.Execute(null);
        viewModel.OnClosed();

        Assert.IsFalse(workspace.Undo.UndoPossible);
    }
}
