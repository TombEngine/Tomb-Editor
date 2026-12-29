using System.IO;
using System.Threading;
using TombLib.Utils;

namespace TombLib.Data.Tests.Utils;

/// <summary>
/// A save that ends early leaves the old file as it was, to the last byte, and nothing else in the folder.
/// </summary>
[TestClass]
public class SafeFileWriterTests
{
    private static readonly byte[] s_old = [1, 2, 3, 4, 5];

    private string _folder = string.Empty;
    private string _file = string.Empty;

    [TestInitialize]
    public void CreateFile()
    {
        _folder = Directory.CreateTempSubdirectory("te-safe-save-").FullName;
        _file = Path.Combine(_folder, "file.bin");
        File.WriteAllBytes(_file, s_old);
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        File.SetAttributes(_file, FileAttributes.Normal);
        Directory.Delete(_folder, recursive: true);
    }

    [TestMethod]
    public void TheNewContentReplacesTheOld()
    {
        SafeFileWriter.Write(_file, stream =>
        {
            stream.Write([0, 0, 9]);
            stream.Position = 0;
            stream.WriteByte(7);
        });

        CollectionAssert.AreEqual(new byte[] { 7, 0, 9 }, File.ReadAllBytes(_file));
        AssertOnlyTheFile();
    }

    [TestMethod]
    [DataRow(typeof(IOException))]
    [DataRow(typeof(UnauthorizedAccessException))]
    [DataRow(typeof(InvalidOperationException))]
    [DataRow(typeof(OperationCanceledException))]
    public void AWriteThatBreaksOffHalfwayKeepsTheOldFileAndTellsWhy(Type exceptionType)
    {
        var failure = (Exception)(Activator.CreateInstance(exceptionType, "Broken off.") ?? throw new InvalidOperationException());
        Exception? thrown = null;

        try
        {
            SafeFileWriter.Write(_file, stream =>
            {
                stream.Write(new byte[1000000]);
                throw failure;
            });
        }
        catch (Exception exception)
        {
            thrown = exception;
        }

        Assert.AreSame(failure, thrown);
        AssertUntouched();
    }

    [TestMethod]
    public void AReadOnlyFileIsRefused()
    {
        File.SetAttributes(_file, FileAttributes.ReadOnly);

        Assert.ThrowsException<UnauthorizedAccessException>(() => SafeFileWriter.Write(_file, static stream => stream.WriteByte(9)));
        AssertUntouched();
    }

    [TestMethod]
    public void AMissingFolderIsAnError()
        => Assert.ThrowsException<DirectoryNotFoundException>(() => SafeFileWriter.Write(Path.Combine(_folder, "missing", "file.bin"), static stream => stream.WriteByte(9)));

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ASaveThroughALinkKeepsTheLinkAndWritesItsFile(bool isGone)
    {
        string link = Path.Combine(_folder, "link.bin");

        TestLinks.Create(link, _file);

        if (isGone)
            File.Delete(_file);

        AssertSavedThrough(link);
    }

    [TestMethod]
    public void ASaveThroughALinkToAShareWritesItsFile()
    {
        string link = Path.Combine(_folder, "link.bin");

        TestLinks.Create(link, TestLinks.GetSharePath(_file));
        AssertSavedThrough(link);
    }

    [TestMethod]
    public void AReadOnlyFileBehindALinkIsRefused()
    {
        string link = Path.Combine(_folder, "link.bin");

        TestLinks.Create(link, _file);
        File.SetAttributes(_file, FileAttributes.ReadOnly);

        Assert.ThrowsException<UnauthorizedAccessException>(() => SafeFileWriter.Write(link, static stream => stream.WriteByte(9)));
        CollectionAssert.AreEqual(s_old, File.ReadAllBytes(_file));
    }

    // A window saves on its own thread, which runs nothing that is posted to it until the save returns.
    [TestMethod]
    public void ASaveOnTheThreadOfAWindowDoesNotWaitForThatThread()
    {
        int savedOn = 0;

        var window = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new SilentSynchronizationContext());

            SafeFileWriter.Write(_file, stream =>
            {
                savedOn = Environment.CurrentManagedThreadId;
                stream.Write(new byte[1000000]);
            });
        })
        {
            IsBackground = true
        };

        window.Start();

        Assert.IsTrue(window.Join(TimeSpan.FromSeconds(30)), "The save returns.");
        Assert.AreEqual(window.ManagedThreadId, savedOn, "The content is written by the thread that owns the level.");
        Assert.AreEqual(1000000, new FileInfo(_file).Length);
    }

    private void AssertSavedThrough(string link)
    {
        SafeFileWriter.Write(link, static stream => stream.WriteByte(9));

        CollectionAssert.AreEqual(new byte[] { 9 }, File.ReadAllBytes(_file));
        Assert.IsNotNull(new FileInfo(link).LinkTarget, "The link stays.");
        Assert.AreEqual(2, Directory.GetFileSystemEntries(_folder).Length, "Nothing else is left.");
    }

    private void AssertUntouched()
    {
        CollectionAssert.AreEqual(s_old, File.ReadAllBytes(_file));
        AssertOnlyTheFile();
    }

    private void AssertOnlyTheFile()
        => CollectionAssert.AreEqual(new[] { _file }, Directory.GetFileSystemEntries(_folder));

    private sealed class SilentSynchronizationContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state) { }

        public override void Send(SendOrPostCallback d, object? state) { }
    }
}
