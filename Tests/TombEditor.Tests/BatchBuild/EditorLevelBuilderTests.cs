using System.IO;
using TestSupport;
using TombEditor.Documents;
using TombEditor.BatchBuild;
using TombEditor.Commands.LevelFiles;
using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;

namespace TombEditor.Tests.BatchBuild;

// The level builder with the real loader and a real editor object, but a level that stops before the compiler (no GPU, no wad files, no window).
[TestClass]
public class EditorLevelBuilderTests
{
    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
    {
        _folder = Path.Combine(Path.GetTempPath(), "teb-" + Guid.NewGuid().ToString("N"));
        _ = Directory.CreateDirectory(_folder);
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void AFileThatIsNotThere_IsFileMissing()
    {
        BatchLevelResult result = Build(Path.Combine(_folder, "none.prj2"), out _);

        Assert.AreEqual(BatchLevelStatus.Failed, result.Status);
        Assert.AreEqual(BatchFailure.FileMissing, result.Failure);
    }

    [TestMethod]
    public void AFileThatIsNotALevelProject_IsOpenFailed()
    {
        string file = Path.Combine(_folder, "broken.prj2");

        File.WriteAllText(file, "not a level project");

        BatchLevelResult result = Build(file, out _);

        Assert.AreEqual(BatchLevelStatus.Failed, result.Status);
        Assert.AreEqual(BatchFailure.OpenFailed, result.Failure);
    }

    // The case that stopped the legacy batch build behind a message box: a level project without a wad went on to the compiler, which refused it.
    [TestMethod]
    public void ALevelProjectWithoutAWad_IsNoWad_AndNeverReachesTheCompiler()
    {
        string file = Path.Combine(_folder, "empty.prj2");

        Prj2Writer.SaveToPrj2(file, Level.CreateSimpleLevel());

        BatchLevelResult result = Build(file, out List<string> messages);

        Assert.AreEqual(BatchLevelStatus.Failed, result.Status);
        Assert.AreEqual(BatchFailure.NoWad, result.Failure);
        Assert.IsNull(result.OutputPath);
        StringAssert.Contains(result.Message, "wad");
        Assert.IsFalse(messages.Any(message => message.Contains("Compiler", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public void ALevelProjectOfAGameVersionThatNobodyKnows_IsUnsupportedProject()
    {
        string file = Path.Combine(_folder, "newer.prj2");
        var level = Level.CreateSimpleLevel();

        level.Settings.GameVersion = (TRVersion.Game)19;
        Prj2Writer.SaveToPrj2(file, level);

        BatchLevelResult result = Build(file, out _);

        Assert.AreEqual(BatchLevelStatus.Failed, result.Status);
        Assert.AreEqual(BatchFailure.UnsupportedProject, result.Failure);
        Assert.AreEqual(LevelFileServices.UnknownGameVersionMessage((TRVersion.Game)19), result.Message);
    }

    [TestMethod]
    public void TheBatchPathShowsNoDialog_ForAnUnloadableResource()
    {
        // The reporter that the runner gives never asks: a resource that cannot be loaded is a warning.
        var output = new StringWriter { NewLine = "\n" };
        var reporter = new BatchProgressReporter(new BatchReport(output), 4);

        reporter.RaiseDialog(new DialogDescriptonWadUnloadable { Settings = new LevelSettings(), Wad = new ReferencedWad(new LevelSettings(), "missing.wad2") });

        StringAssert.StartsWith(output.ToString(), "TEB\tWARN\t4\tThe wad 'missing.wad2' could not be loaded");
    }

    // The whole path with the real loader and the real compiler: a project with the wad of the repository, built to a file, with no window and no GPU.
    [TestMethod]
    public void ALevelProjectWithAWad_IsCompiledToItsOutputFile_AndTheRunnerReportsEveryEntry()
    {
        string wad = FindRepositoryFile("TombEditor", "Resources", "assets", "Wads", "TombEngine.wad2");

        CatalogSetup.EnsureLoaded();

        string good = WriteProject("good", wad);
        string customFolder = Path.Combine(_folder, "custom");
        var list = new BatchCompileList { Location = customFolder };

        list.Files.AddRange([good, Path.Combine(_folder, "missing.prj2"), "notes.txt"]);

        var output = new StringWriter { NewLine = "\n" };
        using var editor = new Editor(new ImmediateSynchronizationContext(), TestSettings.Create(), Level.CreateSimpleLevel());

        BatchExitCode code = new BatchRunner(new EditorLevelBuilder(editor.Service<ILevelOpener>()), new BatchReport(output)).Run(list);

        string[] lines = output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        string compiled = Path.Combine(customFolder, "good.ten");

        Assert.AreEqual(BatchExitCode.BuildFailed, code);
        Assert.IsTrue(File.Exists(compiled), "The level was not compiled to the custom folder.");
        Assert.IsFalse(File.Exists(Path.Combine(_folder, "out", "good.ten")));
        Assert.AreEqual("TEB\tSTART\t1\t3", lines[0]);
        CollectionAssert.Contains(lines, "TEB\tRESULT\t1\tOK\t\t" + compiled + "\t");
        Assert.IsTrue(lines.Any(line => line.StartsWith("TEB\tPROGRESS\t1\t100\t", StringComparison.Ordinal)));
        Assert.IsTrue(lines.Any(line => line.StartsWith("TEB\tRESULT\t2\tFAILED\tFILE_MISSING\t", StringComparison.Ordinal)));
        Assert.IsTrue(lines.Any(line => line.StartsWith("TEB\tRESULT\t3\tSKIPPED\tNOT_PRJ2\t", StringComparison.Ordinal)));
        Assert.AreEqual("TEB\tEND\t1\t1\t1\t3", lines[^1]);
    }

    private string WriteProject(string name, string wadPath)
    {
        string file = Path.Combine(_folder, name + ".prj2");
        var level = Level.CreateSimpleLevel();

        level.Settings.LevelFilePath = file;
        level.Settings.GameVersion = TRVersion.Game.TombEngine;
        level.Settings.Wads.Add(new ReferencedWad(level.Settings, wadPath));
        level.Settings.GameLevelFilePath = Path.Combine(_folder, "out", name + ".ten");

        Prj2Writer.SaveToPrj2(file, level);

        return file;
    }

    private static string FindRepositoryFile(params string[] parts)
    {
        for (string? folder = AppContext.BaseDirectory; folder is not null; folder = Path.GetDirectoryName(folder))
        {
            string candidate = Path.Combine([folder, .. parts]);

            if (File.Exists(candidate))
                return candidate;
        }

        throw new AssertInconclusiveException("The repository file " + Path.Combine(parts) + " was not found above the test folder.");
    }

    private BatchLevelResult Build(string file, out List<string> messages)
    {
        using var editor = new Editor(new ImmediateSynchronizationContext(), TestSettings.Create(), Level.CreateSimpleLevel());
        var collected = new List<string>();
        var builder = new EditorLevelBuilder(editor.Service<ILevelOpener>());

        messages = collected;

        return builder.Build(file, outputFolder: null, new CollectingReporter(collected), CancellationToken.None);
    }

    private sealed class ImmediateSynchronizationContext : SynchronizationContext
    {
        public override void Send(SendOrPostCallback callback, object? state)
            => callback(state);
    }

    private sealed class CollectingReporter : IProgressReporter
    {
        private readonly List<string> _messages;

        public CollectingReporter(List<string> messages)
            => _messages = messages;

        public void ReportWarn(string message) => _messages.Add(message);

        public void ReportInfo(string message) => _messages.Add(message);

        public void ReportProgress(float progress, string message) => _messages.Add(message);

        public void RaiseDialog(IDialogDescription description) => _messages.Add("dialog: " + description.GetType().Name);
    }
}
