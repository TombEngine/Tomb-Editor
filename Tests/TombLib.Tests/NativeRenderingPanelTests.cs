using Moq;
using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using TombLib.Input;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.WPF.Controls.Rendering;
using DrawingPoint = System.Drawing.Point;
using WpfSize = System.Windows.Size;

namespace TombLib.Test;

[TestClass]
public class NativeRenderingPanelTests
{
    [TestMethod]
    public void SurfaceCreatesNativeChildAndPreservesScreenCoordinates()
    {
        StaTest.Run(() => {
            using var source = CreateSource();
            using var panel = new RenderingPanel();
            source.RootVisual = panel;
            panel.Measure(new WpfSize(160.0, 120.0));
            panel.Arrange(new Rect(0.0, 0.0, 160.0, 120.0));

            Assert.AreNotEqual(IntPtr.Zero, panel.Handle);
            Assert.AreNotEqual(0, GetClassLong(panel.Handle, -26) & 8, "The native window class must synthesize double-click messages.");
            Assert.AreEqual(source.Handle, GetParent(panel.Handle));
            Assert.IsInstanceOfType(panel, typeof(HwndHost));
            var point = new DrawingPoint(37, 49);
            Assert.AreEqual(point, panel.PointToClient(panel.PointToScreen(point)));
            Assert.AreEqual(new Rectangle(DrawingPoint.Empty, panel.ClientSize), panel.ClientRectangle);
        });
    }

    [TestMethod]
    public void TheNativeWindowOfAPanelThatScrolls_CoversOnlyThePartInView()
    {
        StaTest.Run(() =>
        {
            using var source = CreateSource();
            using var panel = new RenderingPanel();
            var content = new Canvas { Width = 160.0, Height = 300.0, Children = { panel } };
            var scroller = new ScrollViewer { Content = content, Width = 160.0, Height = 100.0, VerticalAlignment = VerticalAlignment.Top, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };

            // The names of the element hide the ones of the native window.
            ((FrameworkElement)panel).Width = 120.0;
            ((FrameworkElement)panel).Height = 80.0;
            Canvas.SetTop(panel, 60.0);
            source.RootVisual = scroller;
            Update();

            Assert.AreEqual(new Rectangle(0, 60, 120, 40), Place(), "The window ends where the view ends.");

            scroller.ScrollToVerticalOffset(40.0);
            Update();
            Assert.AreEqual(new Rectangle(0, 20, 120, 80), Place(), "All of it is in view.");

            scroller.ScrollToVerticalOffset(90.0);
            Update();
            Assert.AreEqual(new Rectangle(0, 0, 120, 50), Place(), "The window starts where the view starts.");

            scroller.ScrollToVerticalOffset(200.0);
            Update();
            Assert.AreEqual(0, Place().Height, "Nothing of it is in view.");

            void Update()
            {
                scroller.UpdateLayout();
                Dispatcher.CurrentDispatcher.Invoke(static () => { }, DispatcherPriority.ApplicationIdle);
            }

            Rectangle Place()
            {
                Assert.IsTrue(GetWindowRect(panel.Handle, out NativeRect window));
                Assert.IsTrue(GetWindowRect(source.Handle, out NativeRect host));

                return Rectangle.FromLTRB(window.Left - host.Left, window.Top - host.Top, window.Right - host.Left, window.Bottom - host.Top);
            }
        });
    }

    [TestMethod]
    public void NativeMouseMessagesPreserveButtonCoordinatesAndDoubleClicks()
    {
        StaTest.Run(() => {
            using var source = CreateSource();
            using var panel = new RenderingPanel();
            source.RootVisual = panel;
            PointerEventArgs? pressed = null;
            PointerEventArgs? released = null;
            PointerEventArgs? doubleClicked = null;
            panel.MouseDown += (_, args) => pressed = args;
            panel.MouseUp += (_, args) => released = args;
            panel.MouseDoubleClick += (_, args) => doubleClicked = args;
            var location = new IntPtr((49 << 16) | 37);

            SendMessage(panel.Handle, 0x0204, new IntPtr(2), location);
            SendMessage(panel.Handle, 0x0205, IntPtr.Zero, location);
            SendMessage(panel.Handle, 0x0206, new IntPtr(2), location);

            Assert.IsNotNull(pressed);
            Assert.IsNotNull(released);
            Assert.IsNotNull(doubleClicked);
            Assert.AreEqual(PointerButtons.Right, pressed.Button);
            Assert.AreEqual(new DrawingPoint(37, 49), pressed.Location);
            Assert.AreEqual(PointerButtons.Right, released.Button);
            Assert.AreEqual(2, doubleClicked.Clicks);
        });
    }

    [TestMethod]
    public void SurfaceRegistersNativeDropTargetAndDestroysItsWindow()
    {
        StaTest.Run(() => {
            using var source = CreateSource();
            var panel = new RenderingPanel { AllowDrop = true };
            source.RootVisual = panel;
            var handle = panel.Handle;
            Assert.AreEqual(0, RevokeDragDrop(handle));

            panel.Dispose();

            Assert.IsFalse(IsWindow(handle));
        });
    }

    [TestMethod]
    public void NativeDropPreservesManagedEditorObjectsWithoutSerialization()
    {
        StaTest.Run(() => {
            using var source = CreateSource();
            using var panel = new DropProbePanel { AllowDrop = true };
            source.RootVisual = panel;
            var payload = new object();
            var data = new System.Windows.DataObject("EditorObject", payload);
            var field = typeof(RenderingPanel).GetField("_dropTarget", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("The viewport has no native drop target.");
            var target = field.GetValue(panel) ?? throw new InvalidOperationException("The native target was not registered.");
            var enter = target.GetType().GetMethod("DragEnter") ?? throw new InvalidOperationException("Missing OLE drag callback.");
            var point = Activator.CreateInstance(enter.GetParameters()[2].ParameterType);

            enter.Invoke(target, new object?[] { data, 0u, point, 1u });

            Assert.AreSame(payload, panel.ReceivedObject);
        });
    }

    private sealed class DropProbePanel : RenderingPanel
    {
        public object? ReceivedObject { get; private set; }

        protected override void OnDragEnter(PointerDragEventArgs e)
        {
            ReceivedObject = e.Data?.GetData("EditorObject");
            e.Effect = TransferEffects.Copy;
        }
    }

    [TestMethod]
    public void ZeroWidthChildSuspendsPresentationUntilItsNativeSizeReturns()
    {
        StaTest.Run(() =>
        {
            using var panel = new RenderingPanel();
            using var source = CreateSource();
            source.RootVisual = panel;
            panel.Measure(new WpfSize(160, 120));
            panel.Arrange(new Rect(0, 0, 160, 120));
            var device = new Mock<IRhiDevice>();
            var commands = new Mock<ICommandList>();
            commands.Setup(list => list.TryBeginPass(in It.Ref<PassDesc>.IsAny)).Returns(true);
            device.Setup(api => api.BeginCommandList()).Returns(commands.Object);
            device.Setup(api => api.Present(It.IsAny<SwapchainHandle>())).Returns(true);

            // Skip WM_WINDOWPOSCHANGING so HwndHost cannot restore the WPF layout size.
            void ResizeChild(int width)
            {
                const uint flags = 0x0400 | 0x0010 | 0x0004; // NOSENDCHANGING, NOACTIVATE, NOZORDER.
                Assert.IsTrue(SetWindowPos(panel.Handle, IntPtr.Zero, 0, 0, width, 120, flags));
            }

            int draws = 0;
            ResizeChild(0);
            panel.InitializeSurface(device.Object, _ => draws++);
            device.Verify(api => api.CreateSwapchain(in It.Ref<SwapchainDesc>.IsAny), Times.Never);

            ResizeChild(192);
            Assert.AreEqual(1, draws);
            ResizeChild(0);
            Assert.AreEqual(1, draws);
            device.Verify(api => api.ResizeSwapchain(It.IsAny<SwapchainHandle>(), It.IsAny<int>(), It.IsAny<int>()), Times.Never);

            ResizeChild(224);
            Assert.AreEqual(2, draws);
            Assert.IsNull(panel.RenderingError);
            device.Verify(api => api.ResizeSwapchain(It.IsAny<SwapchainHandle>(), 224, 120), Times.Once);
        });
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ResumingAfterASuspendedFramePresentsTheLatestChangesWithoutInput(bool hidden)
    {
        StaTest.Run(() =>
        {
            using var panel = new RenderingPanel();

            void Suspend(bool suspended)
            {
                if (hidden)
                    panel.Visibility = suspended ? Visibility.Hidden : Visibility.Visible;
                else
                    panel.AllowRendering = !suspended;
            }

            Suspend(true);
            using var source = CreateSource();
            source.RootVisual = panel;
            panel.Measure(new WpfSize(160, 120));
            panel.Arrange(new Rect(0, 0, 160, 120));

            var device = new Mock<IRhiDevice>();
            var commands = new Mock<ICommandList>();
            commands.Setup(list => list.TryBeginPass(in It.Ref<PassDesc>.IsAny)).Returns(true);
            device.Setup(api => api.BeginCommandList()).Returns(commands.Object);
            device.Setup(api => api.Present(It.IsAny<SwapchainHandle>())).Returns(true);

            int draws = 0;
            panel.InitializeSurface(device.Object, _ => draws++);
            panel.Invalidate();
            PumpFrames();
            Assert.AreEqual(0, draws);
            device.Verify(api => api.CreateSwapchain(in It.Ref<SwapchainDesc>.IsAny), Times.Never);

            Suspend(false);
            PumpFrames();
            Assert.IsNull(panel.RenderingError);
            Assert.AreEqual(1, draws);
            device.Verify(api => api.CreateSwapchain(in It.Ref<SwapchainDesc>.IsAny), Times.Once);

            Suspend(true);
            const uint flags = 0x0400 | 0x0010 | 0x0004; // NOSENDCHANGING, NOACTIVATE, NOZORDER.
            Assert.IsTrue(SetWindowPos(panel.Handle, IntPtr.Zero, 0, 0, 192, 120, flags));
            Assert.IsTrue(SetWindowPos(panel.Handle, IntPtr.Zero, 0, 0, 224, 120, flags));
            device.Verify(api => api.ResizeSwapchain(It.IsAny<SwapchainHandle>(), It.IsAny<int>(), It.IsAny<int>()), Times.Never);

            Suspend(false);
            panel.Update();
            device.Verify(api => api.ResizeSwapchain(It.IsAny<SwapchainHandle>(), 224, 120), Times.Once);
            Assert.AreEqual(2, draws);
        });

        static void PumpFrames()
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            timer.Tick += (_, _) => frame.Continue = false;
            timer.Start();
            Dispatcher.PushFrame(frame);
            timer.Stop();
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void DiscardedPresentationRetriesOnceWithoutAnotherInputEvent(bool retrySucceeds)
    {
        StaTest.Run(() =>
        {
            using var panel = new RenderingPanel();
            using var source = CreateSource();
            source.RootVisual = panel;
            panel.Measure(new WpfSize(160, 120));
            panel.Arrange(new Rect(0, 0, 160, 120));
            panel.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

            var device = new Mock<IRhiDevice>();
            var commands = new Mock<ICommandList>();
            commands.Setup(list => list.TryBeginPass(in It.Ref<PassDesc>.IsAny)).Returns(true);
            device.Setup(api => api.BeginCommandList()).Returns(commands.Object);

            var frame = new DispatcherFrame();
            int presentations = 0;
            var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            device.Setup(api => api.Present(It.IsAny<SwapchainHandle>())).Returns(() =>
            {
                if (++presentations == 1)
                    return false;

                if (presentations == 2)
                    timeout.Interval = TimeSpan.FromMilliseconds(200);

                return retrySucceeds;
            });

            timeout.Tick += (_, _) => frame.Continue = false;
            panel.InitializeSurface(device.Object, _ => { });
            timeout.Start();
            Dispatcher.PushFrame(frame);
            timeout.Stop();

            Assert.IsNull(panel.RenderingError);
            Assert.AreEqual(2, presentations);
        });
    }

    [TestMethod]
    public void RenderingFailureStopsNativeDrawingAndRaisesOneRecoveryNotification()
    {
        StaTest.Run(() => {
            using var source = CreateSource();
            using var panel = new FailureProbePanel();
            source.RootVisual = panel;
            var failure = new InvalidOperationException("Device lost during drawing.");
            int notifications = 0;
            panel.RenderingFailed += (_, _) => notifications++;

            panel.Fail(failure);
            panel.Fail(new InvalidOperationException("Repeated frame failure."));

            Assert.AreSame(failure, panel.RenderingError);
            Assert.AreEqual(1, notifications);
            Assert.IsFalse(IsWindowVisible(panel.Handle));
        });
    }

    private sealed class FailureProbePanel : RenderingPanel
    {
        public void Fail(Exception exception) => ReportRenderingError(exception);
    }

    [DllImport("user32.dll", EntryPoint = "GetClassLongW")]
    private static extern int GetClassLong(IntPtr window, int index);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr window);

    [TestMethod]
    public void CaptureLastsUntilAllButtonsAreReleasedAndIncludesTheSecondClick()
    {
        StaTest.Run(() =>
        {
            using var source = CreateSource();
            using var panel = new GesturePanel();
            source.RootVisual = panel;
            SendMessage(panel.Handle, 0x0201, new IntPtr(1), IntPtr.Zero);
            SendMessage(panel.Handle, 0x0204, new IntPtr(3), IntPtr.Zero);
            SendMessage(panel.Handle, 0x0205, new IntPtr(1), IntPtr.Zero);
            Assert.IsTrue(panel.Capture);

            SendMessage(panel.Handle, 0x0200, new IntPtr(1), new IntPtr(-1));
            Assert.AreEqual(PointerButtons.Left, panel.LastMove?.Button);
            Assert.AreEqual(new DrawingPoint(-1, -1), panel.LastMove?.Location);

            SendMessage(panel.Handle, 0x0202, IntPtr.Zero, IntPtr.Zero);
            Assert.IsFalse(panel.Capture);

            SendMessage(panel.Handle, 0x0203, new IntPtr(1), IntPtr.Zero);
            Assert.IsTrue(panel.Capture);
            SendMessage(panel.Handle, 0x0202, IntPtr.Zero, IntPtr.Zero);
            Assert.IsFalse(panel.Capture);
            Assert.AreEqual(0, panel.Cancellations);
        });
    }

    [TestMethod]
    public void SecondPressUpdatesTheDragOriginBeforeDoubleClickAndHonorsCancellation()
    {
        StaTest.Run(() =>
        {
            using var source = CreateSource();
            using var panel = new GesturePanel();
            source.RootVisual = panel;
            var origin = new DrawingPoint();
            var secondPress = new DrawingPoint(39, 50);
            var originAtDoubleClick = new DrawingPoint();
            int doubleClicks = 0;
            int releases = 0;
            bool cancel = false;
            panel.MouseDown += (_, args) =>
            {
                origin = args.Location;

                if (cancel && args.Clicks == 2)
                    SendMessage(panel.Handle, 0x001F, IntPtr.Zero, IntPtr.Zero);
            };
            panel.MouseDoubleClick += (_, _) =>
            {
                originAtDoubleClick = origin;
                doubleClicks++;
            };
            panel.MouseUp += (_, _) => releases++;

            void DoubleClick()
            {
                var first = new IntPtr((49 << 16) | 37);
                var second = new IntPtr((secondPress.Y << 16) | secondPress.X);
                SendMessage(panel.Handle, 0x0204, new IntPtr(2), first);
                SendMessage(panel.Handle, 0x0205, IntPtr.Zero, first);
                SendMessage(panel.Handle, 0x0206, new IntPtr(2), second);
                SendMessage(panel.Handle, 0x0205, IntPtr.Zero, second);
            }

            DoubleClick();
            Assert.AreEqual(1, doubleClicks);
            Assert.AreEqual(secondPress, originAtDoubleClick);
            Assert.AreEqual(2, releases);
            Assert.IsFalse(panel.Capture);

            cancel = true;
            DoubleClick();
            Assert.AreEqual(1, panel.Cancellations);
            Assert.AreEqual(1, doubleClicks);
            Assert.AreEqual(3, releases);
            Assert.IsFalse(panel.Capture);
        });
    }

    [TestMethod]
    public void CaptureTransferCancelsTheOldGestureAndIgnoresItsLateRelease()
    {
        StaTest.Run(() =>
        {
            using var source = CreateSource();
            using var other = CreateSource();
            using var first = new GesturePanel();
            using var second = new GesturePanel();
            Assert.IsFalse(first.Capture);
            Assert.IsFalse(first.Focused);
            source.RootVisual = first;
            other.RootVisual = second;
            int releases = 0;
            first.MouseUp += (_, _) => releases++;

            SendMessage(first.Handle, 0x0201, new IntPtr(1), IntPtr.Zero);
            second.Capture = true;
            Assert.AreEqual(1, first.Cancellations);
            first.Capture = false;
            SendMessage(first.Handle, 0x0200, new IntPtr(1), IntPtr.Zero);
            SendMessage(first.Handle, 0x0202, IntPtr.Zero, IntPtr.Zero);

            Assert.IsTrue(second.Capture);
            Assert.AreEqual(0, releases);
            Assert.AreEqual(PointerButtons.None, first.LastMove?.Button);
            second.Capture = false;
        });
    }

    [TestMethod]
    public void InterruptedGestureDoesNotCommitOrLeakIntoTheNextPress()
    {
        StaTest.Run(() =>
        {
            using var source = CreateSource();
            using var panel = new GesturePanel();
            source.RootVisual = panel;
            int releases = 0;
            panel.MouseUp += (_, _) => releases++;

            foreach (int interruption in new[] { 0x0008, 0x001F })
            {
                SendMessage(panel.Handle, 0x0201, new IntPtr(1), IntPtr.Zero);
                SendMessage(panel.Handle, interruption, IntPtr.Zero, IntPtr.Zero);
                Assert.IsFalse(panel.Capture);
                SendMessage(panel.Handle, 0x0202, IntPtr.Zero, IntPtr.Zero);
            }

            Assert.AreEqual(2, panel.Cancellations);
            Assert.AreEqual(0, releases);
            SendMessage(panel.Handle, 0x0201, new IntPtr(1), IntPtr.Zero);
            SendMessage(panel.Handle, 0x0202, IntPtr.Zero, IntPtr.Zero);
            Assert.AreEqual(1, releases);
        });
    }

    private sealed class GesturePanel : RenderingPanel
    {
        public int Cancellations { get; private set; }
        public PointerEventArgs? LastMove { get; private set; }

        protected override void OnPointerCanceled() => Cancellations++;
        protected override void OnMouseMove(PointerEventArgs e) => LastMove = e;
    }

    private static HwndSource CreateSource() => new(new HwndSourceParameters("Native rendering surface regression test")
    {
        PositionX = -10000,
        PositionY = -10000,
        Width = 160,
        Height = 120,
        WindowStyle = unchecked((int)0x80000000)
    });

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);

    [DllImport("ole32.dll")]
    private static extern int RevokeDragDrop(IntPtr window);

    [DllImport("user32.dll")]
    private static extern IntPtr GetParent(IntPtr window);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr window);
}
