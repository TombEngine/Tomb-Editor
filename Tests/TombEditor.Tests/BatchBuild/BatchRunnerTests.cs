using System.IO;
using TombEditor.BatchBuild;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Tests.BatchBuild;

[TestClass]
public class BatchRunnerTests
{
    [TestMethod]
    public void EveryLevelThatBuilds_GivesSuccess_AndTheReportListsEachOne()
    {
        var builder = new FakeBuilder();
        var (runner, output) = Create(builder);
        var list = ListOf(@"C:\L\a.prj2", @"C:\L\b.PRJ2");

        BatchExitCode code = runner.Run(list);

        Assert.AreEqual(BatchExitCode.Success, code);
        CollectionAssert.AreEqual(new[] { @"C:\L\a.prj2", @"C:\L\b.PRJ2" }, builder.Built);

        string[] lines = Lines(output);

        Assert.AreEqual("TEB\tSTART\t1\t2", lines[0]);
        Assert.AreEqual("TEB\tRESULT\t1\tOK\t\tC:\\L\\a.tr4\t", lines.Single(line => line.StartsWith("TEB\tRESULT\t1")));
        Assert.AreEqual("TEB\tEND\t2\t0\t0\t0", lines[^1]);
    }

    [TestMethod]
    public void AFailedLevel_DoesNotStopTheOthers_AndGivesBuildFailed()
    {
        var builder = new FakeBuilder { Results = { [@"C:\L\a.prj2"] = BatchLevelResult.Failed(BatchFailure.NoWad, "No wad.") } };
        var (runner, output) = Create(builder);

        BatchExitCode code = runner.Run(ListOf(@"C:\L\a.prj2", @"C:\L\b.prj2"));

        Assert.AreEqual(BatchExitCode.BuildFailed, code);
        Assert.AreEqual(2, builder.Built.Count);
        CollectionAssert.Contains(Lines(output), "TEB\tRESULT\t1\tFAILED\tNO_WAD\t\tNo wad.");
        Assert.AreEqual("TEB\tEND\t1\t1\t0\t3", Lines(output)[^1]);
    }

    [TestMethod]
    public void AnEntryThatIsNotAPrj2File_IsSkippedAndIsNotAFailure()
    {
        var builder = new FakeBuilder();
        var (runner, output) = Create(builder);

        BatchExitCode code = runner.Run(ListOf(@"C:\L\notes.txt", @"C:\L\a.prj2"));

        Assert.AreEqual(BatchExitCode.Success, code);
        CollectionAssert.AreEqual(new[] { @"C:\L\a.prj2" }, builder.Built);
        CollectionAssert.Contains(Lines(output), "TEB\tRESULT\t1\tSKIPPED\tNOT_PRJ2\t\tThe entry is not a .prj2 file.");
        Assert.AreEqual("TEB\tEND\t1\t0\t1\t0", Lines(output)[^1]);
    }

    [TestMethod]
    public void AListWithoutAPrj2File_IsInvalidArguments_WithAnErrorAndAnEndLineAndNoStart()
    {
        var builder = new FakeBuilder();
        var (runner, output) = Create(builder);

        Assert.AreEqual(BatchExitCode.InvalidArguments, runner.Run(ListOf()));
        Assert.AreEqual(BatchExitCode.InvalidArguments, runner.Run(ListOf(@"C:\L\notes.txt")));

        Assert.AreEqual(0, builder.Built.Count);
        Assert.IsFalse(Lines(output).Any(line => line.StartsWith("TEB\tSTART", StringComparison.Ordinal)));
        Assert.AreEqual("TEB\tERROR\tINVALID_ARGUMENTS\tThe batch list has no .prj2 file.", Lines(output)[0]);
        Assert.AreEqual("TEB\tEND\t0\t0\t0\t2", Lines(output)[1]);
    }

    [TestMethod]
    public void AnExceptionOfTheBuilder_IsAFailedLevelNotACrash()
    {
        var builder = new FakeBuilder { Throws = new InvalidOperationException("Boom.") };
        var (runner, output) = Create(builder);

        BatchExitCode code = runner.Run(ListOf(@"C:\L\a.prj2"));

        Assert.AreEqual(BatchExitCode.BuildFailed, code);
        CollectionAssert.Contains(Lines(output), "TEB\tRESULT\t1\tFAILED\tUNEXPECTED\t\tBoom.");
    }

    [TestMethod]
    public void ACancellation_StopsTheRun_WithCanceled_AndTheRestIsNotTried()
    {
        var builder = new FakeBuilder { Throws = new OperationCanceledException() };
        var (runner, output) = Create(builder);

        BatchExitCode code = runner.Run(ListOf(@"C:\L\a.prj2", @"C:\L\b.prj2"));

        Assert.AreEqual(BatchExitCode.Canceled, code);
        Assert.AreEqual(1, builder.Built.Count);
        CollectionAssert.Contains(Lines(output), "TEB\tRESULT\t1\tCANCELED\tCANCELED\t\tThe build was canceled.");
        Assert.AreEqual("TEB\tEND\t0\t0\t0\t4", Lines(output)[^1]);
    }

    [TestMethod]
    public void TheOutputFolder_ReachesTheBuilder_WhenItsDriveExists_AndIsReportedAndIgnoredWhenNot()
    {
        string folder = Path.Combine(Path.GetTempPath(), "teb-out");
        var builder = new FakeBuilder();
        var (runner, _) = Create(builder);
        var list = ListOf(@"C:\L\a.prj2");

        list.Location = folder;
        _ = runner.Run(list);

        Assert.AreEqual(folder, builder.OutputFolders.Single());

        var secondBuilder = new FakeBuilder();
        var (secondRunner, output) = Create(secondBuilder);
        var relative = ListOf(@"C:\L\a.prj2");

        relative.Location = "relative\\folder";
        _ = secondRunner.Run(relative);

        Assert.IsNull(secondBuilder.OutputFolders.Single());
        Assert.IsTrue(Lines(output).Any(line => line.StartsWith("TEB\tWARN\t0\tThe output folder", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void TheProgressOfTheBuilder_IsWrittenWithTheNumberOfItsEntry()
    {
        var builder = new FakeBuilder { Progress = true };
        var (runner, output) = Create(builder);

        _ = runner.Run(ListOf(@"C:\L\a.prj2", @"C:\L\b.prj2"));

        string[] lines = Lines(output);

        CollectionAssert.Contains(lines, "TEB\tPROGRESS\t2\t50\thalf");
        CollectionAssert.Contains(lines, "TEB\tWARN\t2\tcareful");
        CollectionAssert.Contains(lines, "TEB\tINFO\t1\tinfo");
    }

    private static (BatchRunner Runner, StringWriter Output) Create(IBatchLevelBuilder builder)
    {
        var output = new StringWriter { NewLine = "\n" };

        return (new BatchRunner(builder, new BatchReport(output)), output);
    }

    private static BatchCompileList ListOf(params string[] files)
    {
        var list = new BatchCompileList();

        list.Files.AddRange(files);

        return list;
    }

    private static string[] Lines(StringWriter output)
        => output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);

    private sealed class FakeBuilder : IBatchLevelBuilder
    {
        public List<string> Built { get; } = [];

        public List<string?> OutputFolders { get; } = [];

        public Dictionary<string, BatchLevelResult> Results { get; } = [];

        public Exception? Throws { get; init; }

        public bool Progress { get; init; }

        public BatchLevelResult Build(string prj2Path, string? outputFolder, IProgressReporter progress, CancellationToken cancellationToken)
        {
            Built.Add(prj2Path);
            OutputFolders.Add(outputFolder);

            if (Progress)
            {
                progress.ReportProgress(50.0f, "half");
                progress.ReportWarn("careful");
                progress.ReportInfo("info");
            }

            if (Throws is not null)
                throw Throws;

            return Results.TryGetValue(prj2Path, out BatchLevelResult? result) ? result : BatchLevelResult.Succeeded(Path.ChangeExtension(prj2Path, ".tr4"));
        }
    }
}
