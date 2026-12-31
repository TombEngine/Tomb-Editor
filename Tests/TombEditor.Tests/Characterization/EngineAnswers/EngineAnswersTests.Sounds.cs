using System.Diagnostics;
using System.IO;
using System.Reflection;
using TestSupport;
using TombEditor.Features.Dialogs.LevelSettings;
using TombEditor.LevelBuild;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombEditor.Tests.Characterization.EngineAnswers;

public partial class EngineAnswersTests
{
    // One sound of each area that TRNG puts its sounds in.
    private static readonly int[] s_soundsOfTheAreas = [100, 400, 510, 550, 700, 1000, 1300, 1700];

    private static void AskAboutSounds(EngineTable table, EngineBench bench)
    {
        table.Section("Sounds and the start of the game");

        table.Ask("level settings window: the areas of the sounds " + string.Join(", ", s_soundsOfTheAreas),
            OfLevelSettingsWindow(bench, static window => window.SoundInfos.Select(static row => row.Area.Length == 0 ? "-" : row.Area), static settings => settings.SelectedSounds = [.. s_soundsOfTheAreas]));
        table.Ask("level settings window: the numbers in the areas of the sounds " + string.Join(", ", s_soundsOfTheAreas),
            OfLevelSettingsWindow(bench, static window => window.SoundInfos.Select(static row => row.OriginalId), static settings => settings.SelectedSounds = [.. s_soundsOfTheAreas]));
        table.Ask("level settings window: the sounds that the engine always needs", engine => DetectedSounds(bench.Open(engine), engine, static window => window.AssignHardcodedSoundsCommand.Execute(null)));
        table.Ask("level settings window: the detected sounds of a level with a flood flip effect",
            engine => DetectedSounds(OpenWithAFlood(bench, engine), engine, static window => window.AutodetectSoundsCommand.Execute(null)));

        // The engine that the user picked in the window counts, not the one of the open level.
        table.Ask("level settings window: the detected sounds of a TR4 level with a flood flip effect, after a change to the engine in the window",
            engine => DetectedSounds(OpenWithAFlood(bench, TRVersion.Game.TR4), engine, static window => window.AutodetectSoundsCommand.Execute(null)));

        AskForTheSampleFolder(table, bench);
        AskForTheArgumentsOfTheGame(table, bench);
    }

    private static object DetectedSounds(EngineBench bench, TRVersion.Game engine, Action<LevelSettingsWindowViewModel> detect)
    {
        // A selection would bring up the question whether to clear it.
        bench.LevelSettings.SelectedSounds.Clear();

        using var window = bench.Workspace.MakeWindow<LevelSettingsWindowViewModel>();

        window.GameVersion = engine;

        detect(window);

        return window.SoundInfos.Select(static row => row.Id).Order().ToArray();
    }

    private static EngineBench OpenWithAFlood(EngineBench bench, TRVersion.Game engine)
    {
        Room hall = bench.Open(engine).Handles.Hall;

        hall.AddObject(bench.Level, new TriggerInstance(s_oneSector) { TargetType = TriggerTargetType.FlipEffect, Target = new TriggerParameterUshort(2) });

        return bench;
    }

    // The folders of the stock samples lie beside the program; here each of them holds the one sample of the catalog of the level.
    private static void AskForTheSampleFolder(EngineTable table, EngineBench bench)
    {
        const string SampleName = "engine_answer.wav";

        string assets = Path.Combine(AppContext.BaseDirectory, "Assets");
        string samples = Path.Combine(assets, "Samples");

        if (Directory.Exists(samples))
            throw new InvalidOperationException($"{samples} exists already, so the test does not write its samples there.");

        bool madeAssets = !Directory.Exists(assets);

        try
        {
            foreach (TRVersion.Game version in TRVersion.NativeVersions)
            {
                string folder = Directory.CreateDirectory(Path.Combine(samples, version.ToString())).FullName;

                File.WriteAllBytes(Path.Combine(folder, SampleName), []);
            }

            table.Ask("the folder of the stock samples that a level without samples gets", engine =>
            {
                LevelSettings settings = bench.Open(engine).LevelSettings;
                int before = settings.WadSoundPaths.Count;

                settings.SoundCatalogs.Add(CatalogWith(SampleName));

                return BuildPreparation.AddStockSamples(settings) ? settings.WadSoundPaths.Skip(before).Select(static path => path.Path.Split('\\', '/')[^1]) : "none";
            });
        }
        finally
        {
            Directory.Delete(madeAssets ? assets : samples, recursive: true);
        }
    }

    private static ReferencedSoundCatalog CatalogWith(string sample)
    {
        var catalog = new ReferencedSoundCatalog { LoadException = null };
        PropertyInfo sounds = typeof(ReferencedSoundCatalog).GetProperty(nameof(ReferencedSoundCatalog.Sounds))
            ?? throw new MissingMemberException(nameof(ReferencedSoundCatalog), nameof(ReferencedSoundCatalog.Sounds));

        sounds.SetValue(catalog, new WadSounds([new WadSoundInfo(0) { Name = "Sound", Samples = [new WadSample(sample)] }]));

        return catalog;
    }

    // A script stands in for the game and writes down what it is started with. The quick start is off, because it patches the process that was started.
    private static void AskForTheArgumentsOfTheGame(EngineTable table, EngineBench bench)
    {
        string folder = Directory.CreateTempSubdirectory("EngineAnswers").FullName;

        try
        {
            table.Ask("the arguments that the game is started with", engine =>
            {
                string answer = Path.Combine(folder, engine + ".txt");
                string game = Path.Combine(folder, engine + ".cmd");

                File.WriteAllText(game, $"@echo [%*]> \"{answer}\"\r\n");

                string? error = TombLauncher.TryLaunch(bench.Open(engine, settings =>
                {
                    settings.GameExecutableFilePath = game;
                    settings.GameLevelFilePath = Path.Combine(folder, "data", "level.dat");
                    settings.GameEnableQuickStartFeature = false;
                }).LevelSettings);

                if (error is not null)
                    return "error";

                // The hash is the one of the name of the computer.
                return System.Text.RegularExpressions.Regex.Replace(ReadAnswer(answer), @"(?<=/hash )\d+", "(computer)");
            });
        }
        finally
        {
            DeleteWhenReleased(folder);
        }
    }

    // The command interpreter reads the script once more after the line that writes the answer, so it can have it open for a moment.
    private static void DeleteWhenReleased(string folder)
    {
        var elapsed = Stopwatch.StartNew();

        while (true)
        {
            try
            {
                Directory.Delete(folder, recursive: true);
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException && elapsed.Elapsed < TimeSpan.FromSeconds(10))
            {
                Thread.Sleep(50);
            }
        }
    }

    // Waits for the whole line of the script. Neither the script nor this method needs the file for itself alone: a virus scanner opens a new file at once, and would make a rename by the script fail.
    private static string ReadAnswer(string path)
    {
        var limit = TimeSpan.FromSeconds(60.0);
        var waited = Stopwatch.StartNew();
        string found = "no file";

        while (waited.Elapsed < limit)
        {
            try
            {
                using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));

                found = reader.ReadToEnd();

                if (found.EndsWith('\n'))
                    return found;
            }
            catch (IOException exception)
            {
                found = exception.Message;
            }

            Thread.Sleep(20);
        }

        throw new TimeoutException($"The script that stands in for the game wrote no answer within {limit.TotalSeconds} seconds: {found}");
    }
}
