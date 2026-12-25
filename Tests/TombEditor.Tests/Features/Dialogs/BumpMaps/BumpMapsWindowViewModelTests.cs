using TombEditor.Features.Dialogs.BumpMaps;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Undo;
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
        using var editor = UndoTestSupport.CreateEditor();
        LevelTexture texture = TextureSquares.Add(editor);

        texture.BumpPath = "bump.png";

        var viewModel = editor.MakeWindow<BumpMapsWindowViewModel>(texture);

        viewModel.ToggleCustomFileCommand.Execute(null);

        Assert.IsFalse(viewModel.IsCustomMapped, "The custom file is removed without a file dialog.");

        viewModel.SelectedLevel = BumpMappingLevel.Level2;
        viewModel.MapSelectionProvider = () => TextureSquares.Select(texture, 1, 1, 3, 3);
        viewModel.AssignBumpMapCommand.Execute(null);

        Assert.AreEqual(BumpMappingLevel.Level2, texture.GetBumpMapLevel(2, 2), "The level shows a bump level at once.");

        viewModel.ConfirmCommand.Execute(null);
        viewModel.OnClosed();

        Assert.IsFalse(string.IsNullOrEmpty(viewModel.Title));
        Assert.AreEqual(viewModel.Title, editor.UndoManager.Bridge.NextUndoDescription);

        editor.UndoManager.Undo();

        Assert.AreEqual("bump.png", texture.BumpPath);
        Assert.AreEqual(BumpMappingLevel.None, texture.GetBumpMapLevel(2, 2));
        Assert.IsFalse(editor.UndoManager.UndoPossible, "The window made one step.");

        editor.UndoManager.Redo();

        Assert.IsTrue(string.IsNullOrEmpty(texture.BumpPath));
        Assert.AreEqual(BumpMappingLevel.Level2, texture.GetBumpMapLevel(1, 1));
    }

    [TestMethod]
    public void RemovingTheCustomFileLeavesTheLevelUnsaved()
    {
        using var services = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        LevelTexture texture = TextureSquares.Add(editor);

        texture.BumpPath = "bump.png";
        editor.HasUnsavedChanges = false;

        editor.MakeWindow<BumpMapsWindowViewModel>(texture).ToggleCustomFileCommand.Execute(null);

        Assert.IsTrue(editor.HasUnsavedChanges);
    }

    [TestMethod]
    public void ClosingTheWindowWithoutAChangeMakesNoStep()
    {
        using var services = new DialogServiceScope();
        using var editor = UndoTestSupport.CreateEditor();
        LevelTexture texture = TextureSquares.Add(editor);
        var viewModel = editor.MakeWindow<BumpMapsWindowViewModel>(texture);

        viewModel.SelectedLevel = BumpMappingLevel.None;
        viewModel.MapSelectionProvider = () => TextureSquares.Select(texture, 0, 0, 4, 4);

        viewModel.AssignBumpMapCommand.Execute(null);
        viewModel.OnClosed();

        Assert.IsFalse(editor.UndoManager.UndoPossible);
    }
}
