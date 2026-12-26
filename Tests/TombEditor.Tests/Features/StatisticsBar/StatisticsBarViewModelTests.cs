using TombEditor.Features.StatisticsBar;
using TombEditor.Settings;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Workbench.Settings;

namespace TombEditor.Tests.Features.StatisticsBar;

/// <summary>
/// The step height box of the statistics bar over the settings: it shows the setting without writing it, so the settings file of a start holds no step height that the
/// user did not choose, and a choice in the box is the setting.
/// </summary>
[TestClass]
[DoNotParallelize]
public class StatisticsBarViewModelTests
{
    [TestMethod]
    public void EveryGroupOfTheBarStartsWithItsLabel_SoThatAWrapNeverPartsItFromItsNumbers()
    {
        Editor? previous = Editor.Instance;

        try
        {
            using var editor = new Editor(new ImmediateSynchronizationContext(), TestSettings.Quiet(), Level.CreateSimpleLevel());
            var bar = editor.MakePanel<StatisticsBarViewModel>();

            CollectionAssert.AreEqual(
                new[] { "Rooms", "Objects", "Statics", "Triggers", "Lights", "Cameras", "Flybys", "Room vertices / faces", "Last level output" },
                bar.Groups.Select(static group => group[0].Text.Split(':')[0]).ToArray());

            bar.Cleanup();
        }
        finally
        {
            Editor.Instance = previous;
        }
    }

    [TestMethod]
    public void ShowingTheStepHeightWritesNoSetting_AndAChoiceIsWritten()
    {
        ISettings settings = TestSettings.Quiet();
        Editor? previous = Editor.Instance;

        try
        {
            using var editor = new Editor(new ImmediateSynchronizationContext(), settings, Level.CreateSimpleLevel());
            var bar = editor.MakePanel<StatisticsBarViewModel>();

            Assert.AreEqual(3, bar.StepHeightIndex, "The box shows the step height of the settings, a full click.");
            Assert.IsFalse(settings.IsSet(GeneralSettings.StepHeight, SettingScopes.User), "Showing the default writes no value.");

            bar.StepHeightIndex = 1;

            Assert.AreEqual(64, settings.Get(GeneralSettings.StepHeight));
            Assert.IsTrue(settings.IsSet(GeneralSettings.StepHeight, SettingScopes.User), "A choice is the user's value.");

            bar.Cleanup();
        }
        finally
        {
            Editor.Instance = previous;
        }
    }
}
