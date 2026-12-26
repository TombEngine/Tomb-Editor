using System.Windows.Controls;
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
        => ShownLevelSettings.Run((view, viewModel, workspace) =>
        {
            CheckBox crawl = Box(view, Crawl);
            CheckBox squares = Box(view, Squares);

            Assert.AreEqual((true, false), (crawl.IsEnabled, crawl.IsChecked));
            Assert.AreEqual((true, false), (squares.IsEnabled, squares.IsChecked));

            crawl.IsChecked = true;
            squares.IsChecked = true;
            viewModel.OkCommand.Execute(null);

            Assert.AreEqual((true, true), (workspace.Level.Settings.LaraCanCrawl, workspace.Level.Settings.OnlySquareSurfaces));

            workspace.Undo.Undo();

            Assert.AreEqual((null, false), (workspace.Level.Settings.LaraCanCrawl, workspace.Level.Settings.OnlySquareSurfaces));
            Assert.IsFalse(workspace.Undo.UndoPossible);
        }, static workspace => workspace.Level.Settings.GameVersion = TRVersion.Game.TR1X);

    [TestMethod]
    public void AGameWithoutCrawlingAndTrianglesHasNothingToChoose()
        => ShownLevelSettings.Run((view, viewModel, workspace) =>
        {
            Assert.AreEqual((false, false), (Box(view, Crawl).IsEnabled, Box(view, Crawl).IsChecked));
            Assert.AreEqual((false, true), (Box(view, Squares).IsEnabled, Box(view, Squares).IsChecked), "Agents make no triangles there.");

            viewModel.OkCommand.Execute(null);

            Assert.IsFalse(workspace.Level.Settings.OnlySquareSurfaces, "The page showed the rule of the engine, not a choice.");
        }, static workspace => workspace.Level.Settings.GameVersion = TRVersion.Game.TR2);

    private static CheckBox Box(LevelSettingsWindow view, string property)
        => ShownLevelSettings.Show<CheckBox>(view, box => box.GetBindingExpression(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty)?.ParentBinding.Path.Path == property);
}
