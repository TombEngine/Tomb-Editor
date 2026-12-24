using System.Windows.Controls;
using TestSupport;
using TombEditor.Features.Dialogs.LevelSettings;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.Dialogs.LevelSettings;

/// <summary>The boxes of the Gameplay page of the level settings, in the window that the editor opens: whether Lara crawls, and whether agents make only square floors and ceilings.</summary>
[TestClass]
[DoNotParallelize]
public class LevelSettingsGameplayPageTests
{
    private const string Crawl = nameof(PlayerMovementViewModel.CanCrawl);
    private const string Squares = nameof(LevelSettingsWindowViewModel.OnlySquareSurfaces);

    [TestMethod]
    public void BothBoxesAreOneUndoStepOfTheLevelSettings()
        => ShownLevelSettings.Run((view, viewModel, editor) =>
        {
            CheckBox crawl = Box(view, Crawl);
            CheckBox squares = Box(view, Squares);

            Assert.AreEqual((true, false), (crawl.IsEnabled, crawl.IsChecked));
            Assert.AreEqual((true, false), (squares.IsEnabled, squares.IsChecked));

            crawl.IsChecked = true;
            squares.IsChecked = true;
            viewModel.OkCommand.Execute(null);

            Assert.AreEqual((true, true), (editor.Level.Settings.LaraCanCrawl, editor.Level.Settings.OnlySquareSurfaces));

            editor.UndoManager.Undo();

            Assert.AreEqual((null, false), (editor.Level.Settings.LaraCanCrawl, editor.Level.Settings.OnlySquareSurfaces));
            Assert.IsFalse(editor.UndoManager.UndoPossible);
        }, static editor => editor.Level.Settings.GameVersion = TRVersion.Game.TR1X);

    [TestMethod]
    public void AGameWithoutCrawlingAndTrianglesHasNothingToChoose()
        => ShownLevelSettings.Run((view, viewModel, editor) =>
        {
            Assert.AreEqual((false, false), (Box(view, Crawl).IsEnabled, Box(view, Crawl).IsChecked));
            Assert.AreEqual((false, true), (Box(view, Squares).IsEnabled, Box(view, Squares).IsChecked), "Agents make no triangles there.");

            viewModel.OkCommand.Execute(null);

            Assert.IsFalse(editor.Level.Settings.OnlySquareSurfaces, "The page showed the rule of the engine, not a choice.");
        }, static editor => editor.Level.Settings.GameVersion = TRVersion.Game.TR2);

    private static CheckBox Box(LevelSettingsWindow view, string property)
        => ShownLevelSettings.Show<CheckBox>(view, box => box.GetBindingExpression(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty)?.ParentBinding.Path.Path == property);
}
