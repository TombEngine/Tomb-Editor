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
/// A compile that is cancelled while it writes the level file, after the last step that looks for a cancel: it ends as cancelled, so that nobody reports a new level, and the old level
/// file stays.
/// </summary>
[TestClass]
[DoNotParallelize]
public class CancelledCompileTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR3X)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void ACompileThatIsCancelledWhileItWritesTheFileThrows_AndKeepsTheOldFile(TRVersion.Game version)
    {
        string root = Directory.CreateTempSubdirectory("te-cancel-").FullName;
        string destination = Path.Combine(root, "level.out");
        string previousDirectory = Directory.GetCurrentDirectory();
        Level level = CompileLevels.Build("Steps", version);

        level.Settings.LevelFilePath = Path.Combine(root, "level.prj2");
        level.Settings.GameDirectory = root;
        level.Settings.GameExecutableFilePath = Path.Combine(root, "game.exe");
        level.Settings.WadSoundPaths = [new WadSoundPath(root)];
        File.WriteAllText(destination, "old");

        try
        {
            // A Debug build of the compilers writes diagnostic files to the working folder.
            Directory.SetCurrentDirectory(root);

            using var cancellation = new CancellationTokenSource();
            var reporter = new CancellingReporter(cancellation, "Writing level file");

            using (LevelCompiler compiler = level.IsTombEngine
                ? new LevelCompilerTombEngine(level, destination, reporter)
                : new LevelCompilerClassicTR(level, destination, reporter))
            {
                Assert.ThrowsException<OperationCanceledException>(() => compiler.CompileLevel(cancellation.Token));
            }

            Assert.AreEqual("old", File.ReadAllText(destination));
        }
        finally
        {
            Directory.SetCurrentDirectory(previousDirectory);
            Directory.Delete(root, recursive: true);
        }
    }

    private sealed class CancellingReporter(CancellationTokenSource cancellation, string cancelAt) : IProgressReporter
    {
        public void ReportInfo(string message)
        {
            if (message.Contains(cancelAt, StringComparison.Ordinal))
                cancellation.Cancel();
        }

        public void ReportWarn(string message) { }

        public void ReportProgress(float progress, string message) { }

        public void RaiseDialog(IDialogDescription description) { }
    }
}
