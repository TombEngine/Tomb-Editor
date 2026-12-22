using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using TombLib.Test;
using TombLib.Utils;

namespace TombLib.Tests;

/// <summary>The hand-over of a second start to the copy of a program that runs already (<see cref="SingleInstanceManagement"/>).</summary>
[TestClass]
public class SingleInstanceManagementTests
{
    // A letter with a caron, two Japanese characters and one outside the basic plane: no single code page of Windows has them all.
    private const string UnusualName = "\u017D \u6751\u9577 \U0001F5FF.prj2";

    [TestMethod]
    public void AMutexWhoseOwnerEndedWithoutReleasingIt_IsOwned()
    {
        using var mutex = new Mutex(false);
        var owner = new Thread(() => mutex.WaitOne());

        owner.Start();
        owner.Join();

        Assert.IsTrue(SingleInstanceManagement.TryOwn(mutex, TimeSpan.Zero));

        mutex.ReleaseMutex();
    }

    [TestMethod]
    public void AStart_WaitsForTheWindowOfACopyThatIsStillStarting()
    {
        using var mutex = new HeldMutex();
        int attempts = 0;

        Assert.IsTrue(SingleInstanceManagement.TryHandOver(mutex.Mutex, () => ++attempts == 3, TimeSpan.FromSeconds(30), out bool ownsMutex));
        Assert.IsFalse(ownsMutex, "The other copy took the start.");
        Assert.AreEqual(3, attempts);
    }

    [TestMethod]
    public void AStart_GoesOnItselfWhenTheOtherCopyEnds()
    {
        using var mutex = new HeldMutex();

        Assert.IsTrue(SingleInstanceManagement.TryHandOver(mutex.Mutex, () => { mutex.Release(); return false; }, TimeSpan.FromSeconds(30), out bool ownsMutex));
        Assert.IsTrue(ownsMutex);

        mutex.Mutex.ReleaseMutex();
    }

    [TestMethod]
    public void AStart_IsToldWhenNothingAnswers()
    {
        using var mutex = new HeldMutex();

        Assert.IsFalse(SingleInstanceManagement.TryHandOver(mutex.Mutex, () => false, TimeSpan.Zero, out bool ownsMutex));
        Assert.IsFalse(ownsMutex);
    }

    // An older version sends and reads names in the code page of the system, with the data 0.
    [TestMethod]
    [DataRow(@"C:\Levels\Level 1.prj2", 0)]
    [DataRow(@"C:\Levels\" + UnusualName, 1)]
    public void ASentFile_ArrivesWithEveryCharacterOfItsName(string file, int expectedKind)
    {
        int kind = -1;
        string? received = null;

        StaTest.Run(() =>
        {
            using var window = new HwndSource(0, 0, 0, 0, 0, string.Empty, IntPtr.Zero);

            window.AddHook((IntPtr handle, int message, IntPtr wParam, IntPtr lParam, ref bool handled) =>
            {
                if (message == SingleInstanceManagement.WM_COPYDATA)
                {
                    kind = (int)Marshal.ReadIntPtr(lParam);
                    received = SingleInstanceManagement.ReadFileName(lParam);
                }

                return IntPtr.Zero;
            });

            SingleInstanceManagement.SendFile(window.Handle, file);
        });

        Assert.AreEqual(file, received);
        Assert.AreEqual(expectedKind, kind);
    }

    [TestMethod]
    public void AFile_IsNotSentToACopyWithoutAWindow()
    {
        string folder = Directory.CreateTempSubdirectory("te-instance-").FullName;

        // A program with a name of its own, so the test never meets a process of the user.
        string program = Path.Combine(folder, "te-" + Guid.NewGuid().ToString("N") + ".exe");
        string file = Path.Combine(folder, "level.prj2");

        File.Copy(Path.Combine(Environment.SystemDirectory, "cmd.exe"), program);
        File.WriteAllText(file, string.Empty);

        using Process first = StartWithoutWindow(program);
        using Process second = StartWithoutWindow(program);

        try
        {
            Assert.AreEqual(2, Process.GetProcessesByName(first.ProcessName).Length, "Both copies run.");
            Assert.IsFalse(SingleInstanceManagement.Send(first, [".prj2"], file));
            Assert.IsFalse(SingleInstanceManagement.Bump(first));
        }
        finally
        {
            foreach (Process process in new[] { first, second })
            {
                process.Kill();
                process.WaitForExit();
            }

            DeleteWhenReleased(folder);
        }
    }

    // Windows can hold the file of a program for a moment after the program ended.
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

    // The command interpreter waits for its input, which nothing writes.
    private static Process StartWithoutWindow(string program)
        => Process.Start(new ProcessStartInfo(program) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true })
            ?? throw new InvalidOperationException("The program did not start.");

    // A mutex that another thread has, as another copy of the program would, until it is released or disposed.
    private sealed class HeldMutex : IDisposable
    {
        private readonly ManualResetEventSlim _release = new();
        private readonly Thread _owner;

        public HeldMutex()
        {
            using var held = new ManualResetEventSlim();

            _owner = new Thread(() =>
            {
                Mutex.WaitOne();
                held.Set();
                _release.Wait();
                Mutex.ReleaseMutex();
            });

            _owner.Start();
            held.Wait();
        }

        public Mutex Mutex { get; } = new(false);

        public void Release()
        {
            _release.Set();
            _owner.Join();
        }

        public void Dispose()
        {
            Release();
            Mutex.Dispose();
            _release.Dispose();
        }
    }
}
