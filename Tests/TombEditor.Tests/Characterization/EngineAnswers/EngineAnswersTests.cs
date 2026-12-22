using TestSupport;
using TombLib.LevelData;

namespace TombEditor.Tests.Characterization.EngineAnswers;

/// <summary>
/// What Tomb Editor answers for each engine: what its panels and windows offer, hide or disable, which commands run and which are refused, and what the editor says. The answers are the ones of the code,
/// also where two places disagree; each place has a line of its own then.
/// </summary>
/// <remarks>The golden is <c>Characterization/Goldens/EngineAnswers.txt</c>; see <see cref="EngineTable"/> for its form and how it is written again.</remarks>
[TestClass]
[DoNotParallelize]
public partial class EngineAnswersTests
{
    [TestMethod]
    [Timeout(600_000)]
    public void TheEditorAnswersEveryEngineQuestionAsTheTableSays()
    {
        var table = new EngineTable();

        _ = StaWorker.Run("The engine answers", () =>
        {
            using var bench = new EngineBench();

            AskAboutRooms(table, bench);
            AskAboutSectors(table, bench);
            AskAboutObjects(table, bench);
            AskAboutMenus(table, bench);
            AskAboutTools(table, bench);
            AskAboutLights(table, bench);
            AskAboutTextures(table, bench);
            AskAboutCameras(table, bench);
            AskAboutTriggers(table, bench);
            AskAboutLevelSettings(table, bench);
            AskAboutWads(table, bench);
            AskAboutSounds(table, bench);
            AskAboutLimits(table, bench);

            return true;
        }, TimeSpan.FromMinutes(9));

        // A window needs the application with its styles, which the editor code of the other questions must not find.
        StaUiThread.Run(() =>
        {
            using var bench = new EngineBench();

            AskWhatTheLevelSettingsWindowShows(table, bench);
        });

        table.Verify(CharacterizationPaths.Goldens, "EngineAnswers");
    }

    /// <summary>Reads one property of a view model on a fresh level and disposes the view model.</summary>
    private static Func<TRVersion.Game, object?> Of<TViewModel>(EngineBench bench, Func<EngineBench, TViewModel> create, Action<TViewModel> close, Func<TViewModel, object?> read, Action<LevelSettings>? change = null)
        => engine =>
        {
            TViewModel viewModel = create(bench.Open(engine, change));

            try
            {
                return read(viewModel);
            }
            finally
            {
                close(viewModel);
            }
        };
}
