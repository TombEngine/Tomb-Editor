using System.ComponentModel;
using System.Runtime.CompilerServices;
using TombEditor.Features.Dialogs.LevelSettings;
using TombLib.WPF;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using LevelSettingsData = TombLib.LevelData.LevelSettings;

namespace TombEditor.Tests.Features.Dialogs.LevelSettings;

/// <summary>The Player movement group of the level settings window.</summary>
[TestClass]
public class PlayerMovementViewModelTests
{
    [TestMethod]
    public void TheJumpHeightsAreATextThatNoSettingChanges()
    {
        var window = (LevelSettingsWindowViewModel)RuntimeHelpers.GetUninitializedObject(typeof(LevelSettingsWindowViewModel));
        ILocalizationService text = new LocalizationService(AppLocalization.CreateEnglish()).WithKeysFor((INotifyPropertyChanged)window);
        var settings = new LevelSettingsData();
        var movement = new PlayerMovementViewModel(settings, text);
        string before = movement.JumpHeights;

        StringAssert.Contains(before, $"rises {3.7:0.0} clicks, grabs a ledge of up to 7 clicks, hits a ceiling lower than {7.1:0.0} clicks");
        StringAssert.Contains(before, $"rises {3.1:0.0} clicks, hits a ceiling lower than {6.1:0.0} clicks");

        movement.ClimbHeight = 512;

        Assert.AreEqual(before, movement.JumpHeights);
        Assert.AreEqual(512, settings.MovementProfile.ClimbHeight);
    }
}
