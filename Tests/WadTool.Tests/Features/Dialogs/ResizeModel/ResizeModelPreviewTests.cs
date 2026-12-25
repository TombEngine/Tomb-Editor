#nullable enable

using DarkUI.WPF.CustomControls;
using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.Windowing;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using TestSupport;
using TombLib.Graphics;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using TombLib.WPF;
using TombLib.WPF.Services;
using WadTool.Commands;
using WadTool.Controls;
using WadTool.Features.Dialogs.ResizeModel;
using WadTool.Operations;
using WadTool.Services;
using WadTool.Sessions;
using WadTool.Tests.Infrastructure;

namespace WadTool.Tests.Features.Dialogs.ResizeModel;

/// <summary>The preview of the resize in the 3D view of the main window.</summary>
[TestClass]
[DoNotParallelize]
public sealed class ResizeModelPreviewTests
{
    private static readonly WadMoveableId Id = new(WadFixture.RichMoveableId);

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EveryChangeIsPreviewedAsTheResizeWouldMakeIt_AndTheWadStaysAsItIs(bool isResizedAlready)
    {
        Assert.IsTrue(AppLocalization.Instance.LoadLanguage("EN"));

        var wad = WadFixture.Create();
        var moveable = wad.Moveables[Id];
        moveable.Bones[0].Mesh.VertexPositions[0] = new Vector3(1000, 0, 0);

        if (isResizedAlready)
            wad.Moveables[Id] = moveable = (WadMoveable)WadModelResize.Resize(wad, moveable, new Vector3(1.25f, 1.5f, 0.75f), true)!;

        string before = WadTextDump.Dump(wad);
        var preview = new RecordingPreview();
        var window = new ResizeModelWindowViewModel(wad, moveable, static (_, _) => { }, new LocalizationService(), preview);
        Assert.AreEqual(0, preview.Shown.Count, "The view shows this size already.");

        window.KeepProportions = false;
        window.Y = 2.0;
        window.X = 0.5;
        Assert.AreEqual(2, preview.Shown.Count);

        var expected = (WadMoveable)WadModelResize.Resize(wad, moveable, new Vector3(0.5f, 2, isResizedAlready ? 0.75f : 1.0f), true, true)!;
        var actual = (WadMoveable)preview.Shown[^1]!;

        for (int i = 0; i < expected.Bones.Count; i++)
        {
            Assert.AreEqual(expected.Bones[i].Translation, actual.Bones[i].Translation);
            CollectionAssert.AreEqual(expected.Bones[i].Mesh.ToByteArray(), actual.Bones[i].Mesh.ToByteArray());
        }

        CollectionAssert.AreEqual(expected.Skin!.ToByteArray(), actual.Skin!.ToByteArray());
        Assert.AreEqual(expected.Animations[0].KeyFrames[0].Offset, actual.Animations[0].KeyFrames[0].Offset);
        CollectionAssert.AreEqual(expected.Animations[0].KeyFrames[0].Angles, actual.Animations[0].KeyFrames[0].Angles);

        window.X = 128.0;
        Assert.AreNotEqual(string.Empty, window.Problem);
        Assert.IsNull(preview.Shown[^1], "Factors that do not fit keep the last picture.");

        window.ResetCommand.Execute(null);
        Assert.AreEqual(string.Empty, window.Problem);
        Assert.AreEqual(isResizedAlready, moveable != preview.Shown[^1]);
        Assert.AreEqual(new Vector3(1000, 0, 0), ((WadMoveable)preview.Shown[^1]!).Bones[0].Mesh.VertexPositions[0], "1 is the original size.");
        Assert.AreEqual(before, WadTextDump.Dump(wad));

        // A position of a key frame that gets too large is told only by the resize; the picture stays.
        moveable.Animations[0].KeyFrames[0].Offset = new Vector3(0, 30000, 0);
        Assert.IsNull(WadModelResize.TryCreatePreview(wad, moveable, new Vector3(3)));
    }

    [DataTestMethod]
    [DataRow("Resize")]
    [DataRow("Cancel")]
    [DataRow("Escape")]
    [DataRow("Close")]
    public void TheMainWindowShowsTheSizeWhileTheWindowIsOpen(string wayOut)
        => StaUiThread.Run(() =>
        {
            Assert.IsTrue(AppLocalization.Instance.LoadLanguage("EN"));

            using var host = new WadToolTestHost(realDialogs: true);
            using var located = new LocatedServices(host.Provider);
            host.Wads.Destination = WadFixture.Create();
            var wad = host.Wads.Destination;
            var main = host.Provider.GetRequiredService<MainWindow>();
            var panel = (PanelRenderingMainPreview)((Border)main.FindName("panel3DHost")).Child;
            host.Workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = Id };
            host.Wads.MarkSaved();

            var moveable = wad.Moveables[Id];
            var camera = panel.Camera;
            string before = WadTextDump.Dump(wad);
            List<IWadObject?> pictures = [];

            using var answer = new DialogAnswer<ResizeModelWindowViewModel>(dialog =>
            {
                var window = Application.Current.Windows.OfType<Window>().Single(window => (window.Content as FrameworkElement)?.DataContext == dialog || window.DataContext == dialog);

                foreach (double factor in new[] { 1.5, 2.0 })
                {
                    InputWindow.Find<NumericUpDown>(window).First().Value = factor;
                    InputWindow.Flush();
                    Assert.AreEqual(moveable.Bones[1].Translation * (float)factor, ((WadMoveable)panel.CurrentObject!).Bones[1].Translation);
                }

                Assert.AreEqual(before, WadTextDump.Dump(wad));
                Assert.IsFalse(host.History.CanUndo);
                Assert.IsFalse(host.Wads.HasUnsavedChanges);

                switch (wayOut)
                {
                    case "Resize":
                        dialog.ConfirmCommand.Execute(null);
                        break;

                    case "Cancel":
                        dialog.CancelCommand.Execute(null);
                        break;

                    case "Escape":
                        _ = InputManager.Current.ProcessInput(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, Environment.TickCount, Key.Escape) { RoutedEvent = Keyboard.KeyDownEvent });
                        break;

                    default:
                        window.Close();
                        break;
                }

                pictures.Add(panel.CurrentObject);
            });

            host.Provider.GetRequiredService<IWadToolDialogs>().ResizeModel();
            Assert.IsTrue(answer.WasAsked);
            InputWindow.Flush();

            Assert.AreSame(wad.Moveables[Id], panel.CurrentObject);
            Assert.AreSame(camera, panel.Camera, "The camera stays, also after the resize.");
            Assert.AreEqual(wayOut == "Resize", host.Wads.HasUnsavedChanges);
            Assert.AreEqual(wayOut == "Resize", host.History.CanUndo);

            if (wayOut == "Resize")
            {
                Assert.AreEqual(moveable.Bones[1].Translation * 2.0f, wad.Moveables[Id].Bones[1].Translation);
                Assert.AreNotSame(moveable, pictures.Single(), "The old size does not show between the preview and the resized object.");
            }
            else
            {
                Assert.AreSame(moveable, panel.CurrentObject);
                Assert.AreEqual(before, WadTextDump.Dump(wad));
            }
        });

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TheMouseMovesTheCameraWhileTheWindowIsOpen_AndReachesNothingElse(bool isAccepted)
        => StaUiThread.Run(() =>
        {
            Assert.IsTrue(AppLocalization.Instance.LoadLanguage("EN"));

            using var host = new WadToolTestHost(realDialogs: true, agentEnabled: true);
            using var located = new LocatedServices(host.Provider);
            host.Wads.Destination = WadFixture.Create();
            var wad = host.Wads.Destination;
            var main = host.Provider.GetRequiredService<MainWindow>();
            var panel = (PanelRenderingMainPreview)((Border)main.FindName("panel3DHost")).Child;

            // The view turns the model by itself while its window is active.
            panel.AnimatePreview = false;

            // Closing the main window would end the application of the tests.
            main.Show();
            InputWindow.Flush();

            try
            {
                var selection = new MainSelection { WadArea = WadArea.Destination, Id = Id };
                host.Workspace.MainSelection = selection;
                host.Wads.MarkSaved();

                var moveable = wad.Moveables[Id];
                string before = WadTextDump.Dump(wad);
                (float, float, float, Vector3) moved = default;
                Exception? failure = null;

                // The command host would take an exception of the dialog for one of the command.
                using var answer = new DialogAnswer<ResizeModelWindowViewModel>(dialog =>
                {
                    try
                    {
                        MoveCamera(dialog);
                    }
                    catch (Exception exception)
                    {
                        failure = exception;
                    }

                    (isAccepted ? dialog.ConfirmCommand : dialog.CancelCommand).Execute(null);
                });

                void MoveCamera(ResizeModelWindowViewModel dialog)
                {
                    var window = Application.Current.Windows.OfType<Window>().Single(window => (window.Content as FrameworkElement)?.DataContext == dialog);
                    var cover = Application.Current.Windows.OfType<CameraWindow>().Single();
                    nint handle = new WindowInteropHelper(cover).Handle;

                    InputWindow.Find<NumericUpDown>(window).First().Value = 2.0;
                    InputWindow.Flush();
                    var picture = panel.CurrentObject;
                    Assert.AreEqual(moveable.Bones[1].Translation * 2.0f, ((WadMoveable)picture!).Bones[1].Translation);

                    Assert.IsFalse(IsWindowEnabled(new WindowInteropHelper(main).Handle), "The main window takes no mouse and no keys, and cannot be closed by its button.");
                    Assert.IsTrue(IsWindowEnabled(handle));
                    AssertSameBounds(handle, panel.Handle);

                    // The order of the windows is read at once, because Wine changes it later by itself.
                    main.Left += 10.0;
                    Assert.IsTrue(IsAbove(new WindowInteropHelper(window).Handle, handle), "The dialog stays in front.");
                    AssertSameBounds(handle, panel.Handle);
                    Assert.AreEqual(3, SendMessage(handle, MouseActivate, 0, 0), "A click does not activate the window over the view.");

                    // A number that is still being typed.
                    var box = InputWindow.Find<NumericUpDown>(window).ElementAt(1);
                    InputWindow.Type(box, "1.7");

                    var camera = panel.Camera;
                    var start = Describe(camera);

                    Drag(handle, RightDown, RightUp, 0x02);
                    var turned = Describe(camera);
                    Assert.AreNotEqual((start.X, start.Y), (turned.X, turned.Y));
                    Assert.AreEqual((start.Distance, start.Target), (turned.Distance, turned.Target));

                    Drag(handle, MiddleDown, MiddleUp, 0x10);
                    var panned = Describe(camera);
                    Assert.AreNotEqual(turned.Target, panned.Target);
                    Assert.AreEqual((turned.X, turned.Y), (panned.X, panned.Y));

                    _ = SendMessage(handle, MouseWheel, -120 << 16, 0);
                    moved = Describe(camera);
                    Assert.IsTrue(moved.Item3 > panned.Distance, "The wheel zooms out.");

                    Drag(handle, LeftDown, LeftUp, 0x01);
                    _ = SendMessage(handle, MouseMove, 0x02, Point(50, 60));
                    Assert.AreEqual(moved, Describe(camera), "The left button and a button that was pressed elsewhere do nothing.");

                    InputWindow.Flush();
                    Assert.AreSame(camera, panel.Camera);
                    Assert.AreSame(picture, panel.CurrentObject, "The preview stays.");
                    Assert.AreEqual("1.7", box.TextBox!.Text);
                    Assert.IsTrue(box.IsKeyboardFocusWithin, "The keyboard stays in the number box.");
                    Assert.AreEqual(selection, host.Workspace.MainSelection);
                    Assert.AreEqual(before, WadTextDump.Dump(wad));

                    var agent = host.Host.CreateRunner(host.Provider.GetRequiredService<AgentRunGuard>().Begin);
                    var refused = agent.RunAsync(CommandRunRequest.Create(WadToolCommandIds.ObjectRemove, new RemoveObjectsArguments([new(WadObjectIdArgument.Static, 5)]))).GetAwaiter().GetResult();
                    Assert.AreEqual(CommandRunOutcome.Failed, refused.Outcome);
                    StringAssert.Contains(refused.Message, "WadTool is busy");
                    Assert.AreEqual(before, WadTextDump.Dump(wad));
                }

                WadToolCommandTests.Run(host, WadToolCommandIds.ObjectResizeModel);
                InputWindow.Flush();

                Assert.IsTrue(answer.WasAsked);
                Assert.IsNull(failure, failure?.ToString());
                Assert.AreEqual(moved, Describe(panel.Camera), "The camera stays where the user moved it.");
                Assert.AreSame(wad.Moveables[Id], panel.CurrentObject);
                Assert.AreEqual(isAccepted, moveable != wad.Moveables[Id]);
                Assert.AreEqual(0, Application.Current.Windows.OfType<CameraWindow>().Count());
                Assert.IsTrue(IsWindowEnabled(new WindowInteropHelper(main).Handle));
            }
            finally
            {
                main.Hide();
            }
        });

    private static (float X, float Y, float Distance, Vector3 Target) Describe(ArcBallCamera camera)
        => (camera.RotationX, camera.RotationY, camera.Distance, camera.Target);

    private static void Drag(nint window, uint down, uint up, nint held)
    {
        _ = SendMessage(window, down, held, Point(40, 40));
        _ = SendMessage(window, MouseMove, held, Point(70, 55));
        _ = SendMessage(window, up, 0, Point(70, 55));
        _ = SendMessage(window, MouseMove, 0, Point(90, 90));
    }

    private static nint Point(int x, int y)
        => (y << 16) | x;

    private static void AssertSameBounds(nint first, nint second)
    {
        Assert.IsTrue(GetWindowRect(first, out NativeRect actual) && GetWindowRect(second, out NativeRect expected) && actual == expected, "The window lies exactly over the view.");
    }

    private static bool IsAbove(nint first, nint second)
    {
        const uint Next = 2;

        for (nint window = GetWindow(first, Next); window != 0; window = GetWindow(window, Next))
        {
            if (window == second)
                return true;
        }

        return false;
    }

    private const uint MouseActivate = 0x0021;
    private const uint MouseMove = 0x0200;
    private const uint LeftDown = 0x0201;
    private const uint LeftUp = 0x0202;
    private const uint RightDown = 0x0204;
    private const uint RightUp = 0x0205;
    private const uint MiddleDown = 0x0207;
    private const uint MiddleUp = 0x0208;
    private const uint MouseWheel = 0x020A;

    private readonly record struct NativeRect(int Left, int Top, int Right, int Bottom);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(nint window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(nint window, out NativeRect bounds);

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint window, uint relation);

    private sealed class RecordingPreview : IObjectPreview
    {
        public List<IWadObject?> Shown { get; } = [];

        public void Show(Func<IWadObject?> create) => Shown.Add(create());

        public void AllowCamera(Window dialog) { }

        public void End() { }

        public WindowBounds? GetScreenBounds() => null;
    }
}
