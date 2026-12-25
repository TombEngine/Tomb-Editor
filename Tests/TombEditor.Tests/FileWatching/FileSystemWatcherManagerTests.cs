using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using TombEditor.FileWatching;

namespace TombEditor.Tests.FileWatching;

/// <summary>
/// The thread that loads changed files again: a reload that fails is tried once more, and no error ends the thread, which would end the program.
/// </summary>
[TestClass]
public sealed class FileSystemWatcherManagerTests
{
    private static readonly TimeSpan s_limit = TimeSpan.FromSeconds(20);

    // The watcher compares the folders in lower case.
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "te-files-" + Guid.NewGuid().ToString("N"));

    [TestInitialize]
    public void CreateFolder()
        => Directory.CreateDirectory(_folder);

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void AReloadThatFailedOnceIsTriedAgain()
    {
        using var manager = new FileSystemWatcherManager();
        var file = new WatchedFile(Path.Combine(_folder, "a.txt"), static args => args.AttemptIndex == 1 ? throw new IOException("Half a file.") : true);

        manager.UpdateAllFiles([file]);
        File.WriteAllText(file.Path, "a");

        WaitFor(() => file.Reloads == 1);
        Assert.IsTrue(file.Attempts >= 2);
    }

    [TestMethod]
    public void AReloadThatFailsLaterIsTriedAgain_AndCountsAsTheSameAttempts()
    {
        using var manager = new FileSystemWatcherManager();
        var file = new WatchedFile(Path.Combine(_folder, "a.txt"), static args => true);

        file.Reloaded = args => Task.Run(() => manager.Retry(args));
        manager.UpdateAllFiles([file]);
        File.WriteAllText(file.Path, "a");

        WaitFor(() => file.LastAttempt == 2);

        int attempts = file.Attempts;

        Thread.Sleep(500);
        Assert.AreEqual(attempts, file.Attempts, "The last attempt is not followed by another one.");
    }

    [TestMethod]
    public void AReloadThatNeverWorksIsGivenUp()
    {
        using var manager = new FileSystemWatcherManager();
        var file = new WatchedFile(Path.Combine(_folder, "a.txt"), static _ => throw new IOException("Never."));

        manager.UpdateAllFiles([file]);
        File.WriteAllText(file.Path, "a");

        WaitFor(() => file.LastAttempt == 2);

        int attempts = file.Attempts;

        Thread.Sleep(500);
        Assert.AreEqual(attempts, file.Attempts);
    }

    [TestMethod]
    public void AnErrorOfTheWatcherItself_LeavesTheOtherFilesWatched()
    {
        using var manager = new FileSystemWatcherManager();
        var broken = new WatchedFile(Path.Combine(_folder, "broken.txt"), static _ => throw new IOException("Never.")) { NameFails = true };
        var good = new WatchedFile(Path.Combine(_folder, "good.txt"), static _ => true);

        manager.UpdateAllFiles([broken, good]);
        File.WriteAllText(broken.Path, "a");
        WaitFor(() => broken.Attempts >= 1);
        Thread.Sleep(200);
        File.WriteAllText(good.Path, "a");

        WaitFor(() => good.Reloads >= 1);
    }

    // Windows gives a leftover error object of a thread back when the thread ends. An error of .NET would then run code on a thread that .NET has left, which ends the program.
    [TestMethod]
    public void AFileThatIsStillWritten_LeavesNoErrorObjectOnTheThreadOfTheWatcher()
    {
        if (!OperatingSystem.IsWindows())
            Assert.Inconclusive("Only Windows keeps an error object for a thread.");

        using var manager = new FileSystemWatcherManager();
        int errorObject = -1;
        var file = new WatchedFile(Path.Combine(_folder, "a.txt"), args =>
        {
            errorObject = GetErrorInfo(0, out nint error);

            if (error != 0)
                Marshal.Release(error);

            return true;
        });

        manager.UpdateAllFiles([file]);

        using (var written = new FileStream(file.Path, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            written.WriteByte(1);
            written.Flush();
            Thread.Sleep(500);
            Assert.AreEqual(0, file.Attempts, "The watcher waits for the file.");
        }

        WaitFor(() => file.Reloads >= 1);
        Assert.AreEqual(1, errorObject, "There is no error object (S_FALSE).");
    }

    [DllImport("oleaut32.dll")]
    private static extern int GetErrorInfo(uint reserved, out nint errorInfo);

    private static void WaitFor(Func<bool> condition)
    {
        var watch = Stopwatch.StartNew();

        while (!condition())
        {
            Assert.IsTrue(watch.Elapsed < s_limit, "The watcher did not get there.");
            Thread.Sleep(20);
        }
    }

    private sealed class WatchedFile(string path, Func<FileSystemWatcherManager.ReloadArgs, bool> reload) : FileSystemWatcherManager.WatchedObj
    {
        private volatile int _attempts;
        private volatile int _reloads;
        private volatile int _lastAttempt;

        public string Path => path;

        public int Attempts => _attempts;

        public int Reloads => _reloads;

        public int LastAttempt => _lastAttempt;

        public bool NameFails { get; init; }

        public Action<FileSystemWatcherManager.ReloadArgs>? Reloaded { get; set; }

        public override IEnumerable<string> Files => [path];

        public override IEnumerable<string> Directories => [];

        public override string Name => NameFails ? throw new InvalidOperationException("No name.") : path;

        public override bool IsRepresentingSameObject(FileSystemWatcherManager.WatchedObj other)
            => ReferenceEquals(this, other);

        public override void TryReload(FileSystemWatcherManager sender, FileSystemWatcherManager.ReloadArgs e)
        {
            _attempts++;
            _lastAttempt = e.AttemptIndex;

            _ = reload(e);
            _reloads++;
            Reloaded?.Invoke(e);
        }
    }
}
