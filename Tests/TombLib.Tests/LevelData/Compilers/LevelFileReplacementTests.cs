using System.IO;
using System.Threading;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The compiled level takes the place of the old one only when it is written completely. A compile that is cancelled or fails while it writes the file, or that may not replace it, ends
/// with that error, so that nobody reports a new level, and the old level file stays as it was.
/// </summary>
[TestClass]
[DoNotParallelize]
public class LevelFileReplacementTests
{
    private string _root = string.Empty;
    private string _destination = string.Empty;
    private string _previousDirectory = string.Empty;

    [TestInitialize]
    public void CreateOldLevel()
    {
        _root = Directory.CreateTempSubdirectory("te-replace-").FullName;
        _destination = Path.Combine(_root, "level.out");
        File.WriteAllText(_destination, "old");

        // A Debug build of the compilers writes diagnostic files to the working folder.
        _previousDirectory = Directory.GetCurrentDirectory();
        Directory.SetCurrentDirectory(_root);
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        Directory.SetCurrentDirectory(_previousDirectory);
        File.SetAttributes(_destination, FileAttributes.Normal);
        Directory.Delete(_root, recursive: true);
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR3X)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ACompileThatIsCancelledWhileItWritesTheFileThrows_AndKeepsTheOldFile(TRVersion.Game version)
    {
        using var cancellation = new CancellationTokenSource();
        var reporter = new Reporter { Info = message => { if (message.Contains("Writing level file", StringComparison.Ordinal)) cancellation.Cancel(); } };

        Assert.ThrowsException<OperationCanceledException>(() => Compile(version, reporter, cancellation.Token));
        AssertOldFile();
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4, "Writing WAVE sounds")]
    [DataRow(TRVersion.Game.TR3X, "Writing TRX data")]
    [DataRow(TRVersion.Game.TombEngine, "Geometry data size")]
    public void ACompileThatFailsHalfwayThroughTheFileKeepsTheOldFile(TRVersion.Game version, string step)
    {
        var failure = new IOException("The disk is full.");
        var reporter = new Reporter { Progress = message => { if (message.Contains(step, StringComparison.Ordinal)) throw failure; } };

        Assert.AreSame(failure, Assert.ThrowsException<IOException>(() => Compile(version, reporter, CancellationToken.None)));
        AssertOldFile();
    }

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ALevelFileThatMayNotBeReplacedFailsTheCompile(TRVersion.Game version)
    {
        bool reportedFile = false;
        var reporter = new Reporter { Info = message => reportedFile |= message.Contains("Output file", StringComparison.Ordinal) };

        File.SetAttributes(_destination, FileAttributes.ReadOnly);

        Assert.ThrowsException<UnauthorizedAccessException>(() => Compile(version, reporter, CancellationToken.None));
        Assert.IsFalse(reportedFile, "The compiler names the output file only when it is there.");
        AssertOldFile();
    }

    [TestMethod]
    public void ACompileLeavesNoTemporaryFile_AndTouchesNoFileWithTheNameOfTheLevel()
    {
        string neighbour = Path.ChangeExtension(_destination, ".tmp");
        File.WriteAllText(neighbour, "of the user");

        Compile(TRVersion.Game.TR4, new Reporter(), CancellationToken.None);

        Assert.AreEqual("of the user", File.ReadAllText(neighbour));
        Assert.AreNotEqual("old", File.ReadAllText(_destination));
        CollectionAssert.AreEqual(new[] { neighbour }, Directory.GetFiles(_root, "*.tmp"));
    }

    private void Compile(TRVersion.Game version, IProgressReporter reporter, CancellationToken cancelToken)
    {
        Level level = CompileLevels.Build("Steps", version);

        level.Settings.LevelFilePath = Path.Combine(_root, "level.prj2");
        level.Settings.GameDirectory = _root;
        level.Settings.GameExecutableFilePath = Path.Combine(_root, "game.exe");
        level.Settings.WadSoundPaths = [new WadSoundPath(_root)];

        LevelCompiler compiler = level.IsTombEngine
            ? new LevelCompilerTombEngine(level, _destination, reporter)
            : new LevelCompilerClassicTR(level, _destination, reporter);

        compiler.CompileLevel(cancelToken);
    }

    private void AssertOldFile()
    {
        Assert.AreEqual("old", File.ReadAllText(_destination));
        Assert.AreEqual(0, Directory.GetFiles(_root, "*.tmp", SearchOption.AllDirectories).Length, "Nothing is left of the new file.");
    }

    private sealed class Reporter : IProgressReporter
    {
        public Action<string>? Info { get; init; }

        public Action<string>? Progress { get; init; }

        public void ReportInfo(string message)
            => Info?.Invoke(message);

        public void ReportWarn(string message) { }

        public void ReportProgress(float progress, string message)
            => Progress?.Invoke(message);

        public void RaiseDialog(IDialogDescription description) { }
    }
}
