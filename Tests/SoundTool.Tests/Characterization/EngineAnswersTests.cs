#nullable enable

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.Commands;
using SoundTool.Commands;
using SoundTool.Sfx;
using System;
using System.IO;
using System.Linq;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;

namespace SoundTool.Tests.Characterization;

/// <summary>What SoundTool answers for each engine: which of them it builds a MAIN.SFX file for, and what the samples in it become.</summary>
[TestClass]
public class EngineAnswersTests
{
    private string _folder = string.Empty;

    [ClassInitialize]
    public static void LoadCatalogs(TestContext context)
        => CatalogSetup.EnsureLoaded();

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "sound-engines-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void SoundToolAnswersEveryEngineQuestionAsTheTableSays()
    {
        var table = new EngineTable();

        table.Section("MAIN.SFX");
        table.Ask("the engines that a MAIN.SFX file is built for", static engine => MainSfxFile.Versions.Contains(engine));

        foreach (int rate in new[] { 11025, 22050, 44100 })
            table.Ask($"build of a MAIN.SFX file: the format of a sample of {rate} Hz with one channel in the file", engine => FormatInTheFile(engine, rate));

        table.Ask("sfx.build", RunTheBuild);

        table.Verify(Path.Combine(Golden.RepositoryRoot, "Tests", "SoundTool.Tests", "Characterization", "Goldens"), "EngineAnswers");
    }

    private EngineAnswer FormatInTheFile(TRVersion.Game engine, int rate)
    {
        string file = Path.Combine(_folder, "format.sfx");
        var sound = new WadSoundInfo(1) { Name = "STEP", Indexed = true };

        sound.Samples.Add(new WadSample("step.wav"));
        File.WriteAllBytes(Path.Combine(_folder, "step.wav"), TestWaves.Create(rate, [.. Enumerable.Repeat((short)1000, 64)]));

        try
        {
            _ = MainSfxFile.Write([sound], engine, _folder, file);
        }
        catch (ArgumentException exception)
        {
            return new EngineAnswer("refused", exception.Message);
        }

        byte[] wave = File.ReadAllBytes(file);

        // The build writes silence of a rate of its own where Windows has no converter, as under Wine. That rate says nothing about the engine.
        if (wave.AsSpan().SequenceEqual(WadSample.NullSample.Data))
            return new EngineAnswer("the sample could not be converted here");

        int format = wave.AsSpan().IndexOf("fmt "u8) + 8;

        return new EngineAnswer($"{BitConverter.ToInt32(wave, format + 4)} Hz, {BitConverter.ToInt16(wave, format + 14)} bits");
    }

    private EngineAnswer RunTheBuild(TRVersion.Game engine)
    {
        var answer = new EngineAnswer(string.Empty);

        StaUiThread.Run(() =>
        {
            using var host = new SoundToolTestHost();

            _ = Run(host, SoundToolCommandIds.SoundCreate, new SoundCreateArguments(3, "DOOR"));
            _ = Run(host, SoundToolCommandIds.SoundSetIncluded, new SoundSetIncludedArguments([3], true));

            CommandRunResult run = Run(host, SoundToolCommandIds.SfxBuild, new BuildSfxArguments(engine.ToString(), _folder, Path.Combine(_folder, "build.sfx"), Overwrite: true));

            answer = run.Outcome switch
            {
                CommandRunOutcome.Completed => new EngineAnswer("accepted"),
                CommandRunOutcome.InvalidArguments => new EngineAnswer("arguments", run.Message),
                _ => new EngineAnswer(run.Outcome.ToString(), run.Message)
            };
        });

        return answer;
    }

    private static CommandRunResult Run<T>(SoundToolTestHost host, string id, T arguments)
        => host.Host.RunAsync(CommandRunRequest.Create(id, arguments)).GetAwaiter().GetResult();
}
