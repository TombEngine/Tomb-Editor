using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using TestSupport;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.LevelFiles;
using TombEditor.Tests.Infrastructure;
using TombEditor.Tests.Surfaces;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;
using TombLib.WPF;

namespace TombEditor.Tests.LevelFiles;

/// <summary>
/// The user saves the level to go on to a new one or to end the program: extensions hear of the save while the level is open, and nothing else comes in between, neither a second Close nor a file that another copy of
/// the program hands over.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class LeavingALevelTests
{
    private const int WmClose = 0x0010;

    // What comes while the level is written, or what the extension does when it hears of the save.
    private enum Event
    {
        Nothing,
        Close,
        File,
        ExtensionThrows,
        ExtensionCloses
    }

    // One window for all cases, because a file that is handed over closes the other windows of the program. It refuses to close at its last question: the tests share their application, which ends with it.
    [TestMethod]
    [Timeout(300000)]
    public void ASaveIsToldBeforeTheLevelIsLeft_AndNothingComesInBetween() => StaUiThread.Run(static () =>
    {
        string folder = Directory.CreateTempSubdirectory("te-leave-").FullName;
        using var rig = SurfaceRig.Create();
        MainWindow window = rig.Window;
        var heard = new List<string>();
        var messenger = rig.Workspace.Get<IMessenger>();
        var level = rig.Provider.GetRequiredService<IOpenLevel>();
        string saved = Path.Combine(folder, "a.prj2");
        string other = Path.Combine(folder, "b.prj2");
        Window? mainWindow = Application.Current.MainWindow;
        var during = Event.Nothing;

        Prj2Writer.SaveToPrj2(saved, Level.CreateSimpleLevel(TRVersion.Game.TombEngine));
        Prj2Writer.SaveToPrj2(other, Level.CreateSimpleLevel(TRVersion.Game.TombEngine));

        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Left = window.Top = -10000;
        window.ShowInTaskbar = false;
        window.Show();
        Application.Current.MainWindow = window;
        SurfaceRig.PumpUntilIdle();

        nint main = new WindowInteropHelper(window).Handle;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        void Log(string text) => Console.WriteLine($"{clock.ElapsedMilliseconds} {text} enabled={IsWindowEnabled(main)} visible={IsWindowVisible(main)} state={window.WindowState} windows={string.Join("/", Application.Current.Windows.Cast<Window>().Select(w => w.GetType().Name + (w.IsVisible ? "+" : "-")))}");
        HwndSource.FromHwnd(main).AddHook((nint h, int m, nint wp, nint lp, ref bool handled) =>
        {
            if (m is 0x0112 or 0x000A or 0x0010 or 0x0018 or 0x0046)
                Log($"message {m:X} {wp:X} handled={handled}");
            return 0;
        });
        Log("tier " + (System.Windows.Media.RenderCapability.Tier >> 16));

        window.Closing += (_, e) =>
        {
            heard.Add("close");
            e.Cancel = true;
        };
        messenger.Register<LevelSavedMessage>(heard, (_, _) =>
        {
            heard.Add("saved " + GetName());
            Log("saved, " + during);
            Interrupt(window, during, other);
        });
        messenger.Register<LevelOpenedMessage>(heard, (_, _) => heard.Add("opened " + GetName()));
        level.Saved += _ =>
        {
            heard.Add("told of " + GetName());

            if (during is Event.ExtensionThrows)
                throw new FormatException("In Saved.");

            if (during is Event.ExtensionCloses)
                window.Close();

            return Task.CompletedTask;
        };
        Application.Current.DispatcherUnhandledException += AddException;

        try
        {
            Check(Event.Nothing, isExit: false, "saved a, told of a, opened new");
            Check(Event.Close, isExit: false, "saved a, told of a, opened new, close");
            Check(Event.File, isExit: false, "saved a, told of a, opened new, opened b");
            Check(Event.ExtensionThrows, isExit: false, "saved a, told of a, opened new");
            Check(Event.ExtensionCloses, isExit: false, "saved a, told of a, close, opened new");
            Check(Event.Close, isExit: true, "close, saved a, told of a, end, close");
            Check(Event.File, isExit: true, "close, saved a, told of a, end, opened b");
            Check(Event.ExtensionThrows, isExit: true, "close, saved a, told of a, end");

            // WPF refuses it with an exception, which is that of the extension.
            Check(Event.ExtensionCloses, isExit: true, "close, saved a, told of a, end");
        }
        finally
        {
            Application.Current.DispatcherUnhandledException -= AddException;
            Application.Current.MainWindow = mainWindow;
            window.Hide();
            SurfaceRig.PumpUntilIdle();
            Directory.Delete(folder, true);
        }

        void Check(Event what, bool isExit, string expected)
        {
            during = what;
            rig.Workspace.Level.Settings.LevelFilePath = saved;
            rig.Workspace.Level.KnownFile = DiskFileStamp.Read(saved);
            rig.Workspace.Document.MarkChanged();
            SurfaceRig.PumpUntilIdle();
            heard.Clear();

            using var answers = new DialogAnswers(["Yes"], static _ => { });

            if (isExit)
            {
                window.Close();
                heard.Add("end");
            }
            else
            {
                Assert.IsTrue(rig.Workspace.Get<LevelFileDialogs>().CreateNew(window.GetWin32Window()).IsDone);
            }

            for (int i = 0; i < 100 && heard.Count < expected.Split(", ").Length; i++)
            {
                SurfaceRig.PumpUntilIdle();
                Thread.Sleep(50);
            }

            SurfaceRig.PumpUntilIdle();
            Log($"end {what} {isExit}: {string.Join(", ", heard)}");
            Assert.AreEqual(expected, string.Join(", ", heard), $"{what}, {(isExit ? "at the end" : "for a new level")}");
            Assert.AreEqual(0, answers.Left.Count);
        }

        string GetName()
            => Path.GetFileNameWithoutExtension(level.FileName) ?? "new";

        void AddException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            heard.Add(e.Exception.Message);
            e.Handled = true;
        }
    });

    // The Close of the taskbar reaches the window as this message, too. Windows throws the command that the taskbar sends away when it comes during a save, so the test posts what it turns into.
    private static void Interrupt(MainWindow window, Event during, string other)
    {
        nint handle = new WindowInteropHelper(window).Handle;

        if (during is Event.Close)
        {
            Console.WriteLine($"posted {PostMessage(handle, WmClose, 0, 0)} {Marshal.GetLastPInvokeError()}");
        }
        else if (during is Event.File)
        {
            MethodInfo send = typeof(SingleInstanceManagement).GetMethod("SendFile", BindingFlags.Static | BindingFlags.NonPublic)!;

            new Thread(() => send.Invoke(null, [handle, other])) { IsBackground = true }.Start();

            // The file waits at the window before the save has ended.
            Thread.Sleep(500);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool IsWindowEnabled(nint window);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(nint window, int message, nint wParam, nint lParam);
}
