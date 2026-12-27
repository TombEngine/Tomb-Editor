using System.Diagnostics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.IO;
using TombLib.NG;

namespace LevelTimes;

/// <summary>Opens a level and builds it once, as the editor does, and times the steps.</summary>
internal static class LevelRun
{
    /// <summary>Loads the catalogs that lie beside the program, as the editor does when it starts.</summary>
    public static void LoadCatalogs()
    {
        CatalogSetup.EnsureLoaded();
        NgCatalog.LoadCatalog(Path.Combine(AppContext.BaseDirectory, "Catalogs", "NgCatalog.xml"));
    }

    /// <summary>Opens a level and builds it into a file. The report has the messages of the last of the two.</summary>
    /// <param name="levelPath">The path of the .prj2 file.</param>
    /// <param name="outputPath">The path of the level file to write, or <see langword="null"/> to open the level only.</param>
    /// <param name="cancelToken">Ends the opening or the build at its next step.</param>
    public static LevelReport Measure(string levelPath, string? outputPath, CancellationToken cancelToken)
    {
        LoadCatalogs();

        var report = new LevelReport();

        var opening = new StepClock(StepNames.Opening, "File");
        Level level = Prj2Loader.LoadFromPrj2(levelPath, opening, cancelToken, new Prj2Loader.Settings());
        AddPhase(report, "Open", opening);

        if (outputPath is null)
        {
            report.Messages.AddRange(opening.Messages);
            return report;
        }

        using KeptScripts? scripts = KeptScripts.Of(level.Settings);

        // What the opening left behind is not work of the build.
        GC.Collect();

        var building = new StepClock(StepNames.Building, "Start");

        LevelCompiler compiler = level.IsTombEngine
            ? new LevelCompilerTombEngine(level, outputPath, building)
            : new LevelCompilerClassicTR(level, outputPath, building);

        compiler.CompileLevel(cancelToken);
        AddPhase(report, "Build", building);

        // The path of the output is the one text that differs between two runs.
        report.Messages.AddRange(building.Messages.Select(message => message.Replace(outputPath, "<output>", StringComparison.Ordinal)));
        return report;
    }

    private static void AddPhase(LevelReport report, string phase, StepClock clock)
    {
        foreach ((string step, StepCost cost) in clock.Stop())
            report.Steps.Add(($"{phase}: {step}", cost));

        using Process process = Process.GetCurrentProcess();
        report.Peaks.Add((phase, process.PeakWorkingSet64));
    }
}
