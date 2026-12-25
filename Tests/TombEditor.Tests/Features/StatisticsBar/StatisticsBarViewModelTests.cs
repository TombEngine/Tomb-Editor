using System.Reflection;
using Moq;
using TestSupport;
using TombEditor.Features.StatisticsBar;
using TombEditor.Settings;
using TombEditor.Statistics;
using TombEditor.Tests.Characterization;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Statistics;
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
            var bar = new StatisticsBarViewModel(editor);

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
            var bar = new StatisticsBarViewModel(editor);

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

    /// <summary>TRNG saves up to 256 objects safely and loads up to 1024; the original TR4 has 256 for both, so it names the maximum at once.</summary>
    [TestMethod]
    [DataRow(TRVersion.Game.TRNG, 256, null)]
    [DataRow(TRVersion.Game.TRNG, 257, "Safe object count is exceeded.")]
    [DataRow(TRVersion.Game.TRNG, 1024, "Safe object count is exceeded.")]
    [DataRow(TRVersion.Game.TRNG, 1025, "Maximum object count is exceeded.")]
    [DataRow(TRVersion.Game.TR4, 257, "Maximum object count is exceeded.")]
    public void TheWarningAboutTheObjects_NamesTheHigherLimitThatIsExceeded(TRVersion.Game version, int moveables, string? expected)
    {
        CatalogSetup.EnsureLoaded();
        Editor? previous = Editor.Instance;

        try
        {
            using var editor = new Editor(new ImmediateSynchronizationContext(), TestSettings.Quiet(), Level.CreateSimpleLevel(version));
            LevelStatistics counted = LevelStatistics.Empty with { LevelObjects = ObjectCounts.None with { Moveables = moveables } };

            // The statistics of the editor are counted on another thread, so the bar gets them from a stand-in.
            FieldInfo field = typeof(Editor).GetField("_statistics", BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new MissingFieldException(nameof(Editor), "_statistics");
            field.SetValue(editor, Mock.Of<ILevelStatistics>(service => service.Current == counted));

            var bar = new StatisticsBarViewModel(editor);

            if (expected is null)
                Assert.IsFalse(bar.LimitWarning?.Contains("object count", StringComparison.Ordinal) ?? false);
            else
                Assert.IsTrue(bar.LimitWarning?.Contains(expected, StringComparison.Ordinal), bar.LimitWarning);

            bar.Cleanup();
        }
        finally
        {
            Editor.Instance = previous;
        }
    }
}
