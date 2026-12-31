using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using TombEditor.Features.Dialogs.LevelSettings;
using TombLib.LevelData;

namespace TombEditor.Tests.Features.Dialogs.LevelSettings;

/// <summary>The box of the "Reachability limits" page of the level settings that says whether Lara crawls, in the window that the editor opens.</summary>
[TestClass]
[DoNotParallelize]
public class LevelSettingsGameplayPageTests
{
    [TestMethod]
    public void TheBoxIsPartOfTheUndoStepOfTheLevelSettings()
        => ShownLevelSettings.Run((view, viewModel, workspace) =>
        {
            CheckBox crawl = CrawlBox(view);

            Assert.AreEqual((true, false), (crawl.IsEnabled, crawl.IsChecked));

            crawl.IsChecked = true;
            viewModel.OkCommand.Execute(null);

            Assert.AreEqual(true, workspace.Level.Settings.LaraCanCrawl);

            workspace.Undo.Undo();

            Assert.IsNull(workspace.Level.Settings.LaraCanCrawl);
            Assert.IsFalse(workspace.Undo.UndoPossible);
        }, static workspace => workspace.Level.Settings.GameVersion = TRVersion.Game.TR1X);

    [TestMethod]
    public void AGameWithoutCrawlingHasNothingToChoose_AndKeepsTheRuleOfTheFloors()
        => ShownLevelSettings.Run((view, viewModel, workspace) =>
        {
            Assert.AreEqual((false, false), (CrawlBox(view).IsEnabled, CrawlBox(view).IsChecked));

            viewModel.OkCommand.Execute(null);

            Assert.IsNull(workspace.Level.Settings.LaraCanCrawl);
            Assert.IsTrue(workspace.Level.Settings.OnlySquareSurfaces, "The window does not show the rule of the level, and leaves it as it is.");
        }, static workspace =>
        {
            workspace.Level.Settings.GameVersion = TRVersion.Game.TR2;
            workspace.Level.Settings.OnlySquareSurfaces = true;
        });

    private static CheckBox CrawlBox(LevelSettingsWindow view)
        => ShownLevelSettings.Show<CheckBox>(view, static box => box.GetBindingExpression(ToggleButton.IsCheckedProperty)?.ParentBinding.Path.Path == nameof(PlayerMovementViewModel.CanCrawl));
}
