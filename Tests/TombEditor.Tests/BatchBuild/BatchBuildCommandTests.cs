using System.IO;
using TombEditor.BatchBuild;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Tests.BatchBuild;

[TestClass]
public class BatchBuildCommandTests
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
    public void OnlyAnXmlFileAsTheFirstArgument_IsBatchMode()
    {
        Assert.AreEqual("list.xml", BatchBuildCommand.FindListFile(["list.xml"]));
        Assert.AreEqual("LIST.XML", BatchBuildCommand.FindListFile(["LIST.XML", "other"]));
        Assert.IsNull(BatchBuildCommand.FindListFile([]));
        Assert.IsNull(BatchBuildCommand.FindListFile(["level.prj2"]));
        Assert.IsNull(BatchBuildCommand.FindListFile(["level.prj2", "list.xml"]));
    }

    [TestMethod]
    public void AListThatIsNotThere_IsInvalidArguments()
    {
        var (report, output) = Create();

        BatchExitCode code = BatchBuildCommand.Run(Path.Combine(_folder, "none.xml"), report, new CountingBuilder(), pumpDispatcher: false);

        Assert.AreEqual(BatchExitCode.InvalidArguments, code);
        StringAssert.Contains(output.ToString(), "TEB\tERROR\tINVALID_ARGUMENTS\tThe batch list");
        StringAssert.EndsWith(output.ToString(), "TEB\tEND\t0\t0\t0\t2\n");
    }

    [TestMethod]
    public void AListThatIsNotXml_IsInvalidArguments_AndTheFileStays()
    {
        string file = Path.Combine(_folder, "broken.xml");

        File.WriteAllText(file, "this is not a batch list");

        var (report, output) = Create();

        BatchExitCode code = BatchBuildCommand.Run(file, report, new CountingBuilder(), pumpDispatcher: false);

        Assert.AreEqual(BatchExitCode.InvalidArguments, code);
        Assert.IsTrue(File.Exists(file));
        StringAssert.Contains(output.ToString(), "TEB\tERROR\tINVALID_ARGUMENTS\t");
    }

    [TestMethod]
    public void AnEmptyList_IsInvalidArguments_Not_TheEditorWindow()
    {
        string file = WriteList();
        var (report, output) = Create();

        BatchExitCode code = BatchBuildCommand.Run(file, report, new CountingBuilder(), pumpDispatcher: false);

        Assert.AreEqual(BatchExitCode.InvalidArguments, code);
        Assert.IsTrue(File.Exists(file));
        StringAssert.Contains(output.ToString(), "The batch list has no .prj2 file.");
    }

    [TestMethod]
    public void AFinishedRun_DeletesTheListFile_ThroughTheDispatcherPumpToo()
    {
        foreach (bool pump in new[] { false, true })
        {
            string file = WriteList(@"C:\L\a.prj2");
            var (report, output) = Create();
            var builder = new CountingBuilder();

            BatchExitCode code = pump
                ? RunOnStaThread(() => BatchBuildCommand.Run(file, report, builder, pumpDispatcher: true))
                : BatchBuildCommand.Run(file, report, builder, pumpDispatcher: false);

            Assert.AreEqual(BatchExitCode.Success, code, "pump: " + pump);
            Assert.AreEqual(1, builder.Count);
            Assert.IsFalse(File.Exists(file));
            StringAssert.EndsWith(output.ToString(), "TEB\tEND\t1\t0\t0\t0\n");
        }
    }

    [TestMethod]
    public void ABuildThatFailed_StillDeletesTheList_AndACanceledOneKeepsIt()
    {
        string failedFile = WriteList(@"C:\L\a.prj2");
        string canceledFile = WriteList(@"C:\L\b.prj2");

        BatchExitCode failed = BatchBuildCommand.Run(failedFile, Create().Report, new CountingBuilder(BatchLevelResult.Failed(BatchFailure.NoWad, "x")), pumpDispatcher: false);
        BatchExitCode canceled = BatchBuildCommand.Run(canceledFile, Create().Report, new CountingBuilder(throws: new OperationCanceledException()), pumpDispatcher: false);

        Assert.AreEqual(BatchExitCode.BuildFailed, failed);
        Assert.IsFalse(File.Exists(failedFile));
        Assert.AreEqual(BatchExitCode.Canceled, canceled);
        Assert.IsTrue(File.Exists(canceledFile));
    }

    private static BatchExitCode RunOnStaThread(Func<BatchExitCode> action)
    {
        BatchExitCode result = BatchExitCode.UnexpectedError;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                result = action();
            }
            catch (Exception exception)
            {
                error = exception;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (error is not null)
            throw new AssertFailedException("The run threw.", error);

        return result;
    }

    private string WriteList(params string[] files)
    {
        var list = new BatchCompileList();

        list.Files.AddRange(files);

        string path = Path.Combine(_folder, Guid.NewGuid().ToString("N") + ".xml");

        _ = BatchCompileList.SaveToXml(path, list);

        return path;
    }

    private static (BatchReport Report, StringWriter Output) Create()
    {
        var output = new StringWriter { NewLine = "\n" };

        return (new BatchReport(output), output);
    }

    private sealed class CountingBuilder : IBatchLevelBuilder
    {
        private readonly BatchLevelResult? _result;
        private readonly Exception? _throws;

        public CountingBuilder(BatchLevelResult? result = null, Exception? throws = null)
        {
            _result = result;
            _throws = throws;
        }

        public int Count { get; private set; }

        public BatchLevelResult Build(string prj2Path, string? outputFolder, IProgressReporter progress, CancellationToken cancellationToken)
        {
            Count++;

            if (_throws is not null)
                throw _throws;

            return _result ?? BatchLevelResult.Succeeded(Path.ChangeExtension(prj2Path, ".tr4"));
        }
    }
}
