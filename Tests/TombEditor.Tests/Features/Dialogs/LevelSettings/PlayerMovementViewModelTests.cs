using System.ComponentModel;
using System.Runtime.CompilerServices;
using TombEditor.Features.Dialogs.LevelSettings;
using TombLib.LevelData;
using TombLib.WPF;
using TombLib.WPF.Services;
using LevelSettingsData = TombLib.LevelData.LevelSettings;

namespace TombEditor.Tests.Features.Dialogs.LevelSettings;

/// <summary>The "Reachability limits" page of the level settings window.</summary>
[TestClass]
public class PlayerMovementViewModelTests
{
    [TestMethod]
    public void TheJumpHeightsAreATextThatNoSettingChanges()
    {
        var settings = new LevelSettingsData();
        PlayerMovementViewModel movement = Of(settings);
        string before = movement.JumpHeights;

        StringAssert.Contains(before, $"rises {3.7:0.0} clicks, grabs a ledge of up to 7 clicks, hits a ceiling lower than {7.1:0.0} clicks");
        StringAssert.Contains(before, $"rises {3.1:0.0} clicks, hits a ceiling lower than {6.1:0.0} clicks");

        movement.ClimbHeight = 512;

        Assert.AreEqual(before, movement.JumpHeights);
        Assert.AreEqual(512, settings.MovementProfile.ClimbHeight);
    }

    [TestMethod]
    public void TheCrawlBoxShowsWhatHoldsForTheLevel_AndStoresOnlyWhatDiffersFromTheEngine()
    {
        var settings = new LevelSettingsData { GameVersion = TRVersion.Game.TR1X };
        PlayerMovementViewModel movement = Of(settings);
        var told = new List<string?>();

        movement.PropertyChanged += (_, e) => told.Add(e.PropertyName);

        Assert.AreEqual((true, false, true), (movement.HasCrawling, movement.CanCrawl, movement.IsDefault));

        movement.CanCrawl = true;

        Assert.AreEqual((true, true, false), (movement.CanCrawl, settings.LaraCanCrawl, movement.IsDefault));
        CollectionAssert.Contains(told, nameof(PlayerMovementViewModel.CanCrawl));

        movement.CanCrawl = false;

        Assert.IsNull(settings.LaraCanCrawl);
        Assert.IsTrue(movement.IsDefault);

        settings.GameVersion = TRVersion.Game.TR4;
        movement.CrawlHeight = 0;

        Assert.IsFalse(movement.CanCrawl, "A crawl height of 0 means that she never crawls.");

        movement.CanCrawl = true;

        Assert.AreEqual(MovementProfile.Default.CrawlHeight, movement.CrawlHeight);
        Assert.IsNull(settings.LaraCanCrawl);

        movement.CanCrawl = false;
        Assert.IsFalse(settings.LaraCanCrawl);

        movement.ResetCommand.Execute(null);
        Assert.AreEqual((true, true), (movement.CanCrawl, movement.IsDefault));
    }

    [TestMethod]
    public void AGameWithoutCrawlingKeepsTheChoiceAndIgnoresIt()
    {
        var settings = new LevelSettingsData { GameVersion = TRVersion.Game.TR1X, LaraCanCrawl = true };
        PlayerMovementViewModel movement = Of(settings);

        settings.GameVersion = TRVersion.Game.TR2;

        Assert.AreEqual((false, false), (movement.HasCrawling, movement.CanCrawl));

        movement.CanCrawl = true;
        Assert.IsFalse(movement.CanCrawl);

        settings.GameVersion = TRVersion.Game.TR2X;
        Assert.IsTrue(movement.CanCrawl);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR3, false)]
    [DataRow(TRVersion.Game.TR4, true)]
    [DataRow(TRVersion.Game.TombEngine, true)]
    public void TheRowsOfTheRopeAndThePoleAreForTheEnginesThatHaveThem(TRVersion.Game game, bool shown)
    {
        var settings = new LevelSettingsData { GameVersion = game };
        PlayerMovementViewModel movement = Of(settings);

        Assert.AreEqual(shown, movement.HasRopesAndPoles);

        movement.RopeGap = 5.5;
        movement.PoleGap = 1.25;

        Assert.AreEqual((5.5f, 1.25f), (settings.MovementProfile.RopeGap, settings.MovementProfile.PoleGap));
        Assert.IsFalse(movement.IsDefault);

        movement.ResetCommand.Execute(null);
        Assert.AreEqual(MovementProfile.Default, settings.MovementProfile);
    }

    private static PlayerMovementViewModel Of(LevelSettingsData settings)
    {
        var window = (LevelSettingsWindowViewModel)RuntimeHelpers.GetUninitializedObject(typeof(LevelSettingsWindowViewModel));

        return new PlayerMovementViewModel(settings, new LocalizationService(AppLocalization.CreateEnglish()).WithKeysFor((INotifyPropertyChanged)window));
    }
}
