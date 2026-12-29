using Point = System.Drawing.Point;
using Size = System.Drawing.Size;
using System;
using System.Drawing;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using TombLib.Input;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Services;
using TombLib.WPF.Input;

namespace TombLib.WPF.Controls.Rendering;

/// <summary>
/// Owns a native rendering child window within WPF, including swap-chain lifetime and input.
/// </summary>
public partial class RenderingPanel : HwndHost
{
    private const int ChildWindowStyle = 0x56000100;
    private IntPtr _windowHandle;
    private IRhiDevice? _graphicsDevice;
    private RenderSurface? _surface;
    private int _surfaceSamples;
    private bool _resizePending;
    private Action<ICommandList>? _drawCommands;
    private bool _allowRendering = true;
    private bool _renderPending;
    private bool _retryAllowed;
    private readonly Stopwatch _frameClock = Stopwatch.StartNew();
    private TimeSpan _lastFrame;
    private bool _disposing;

    /// <summary>Gets or sets whether pending frames may be rendered.</summary>
    public bool AllowRendering
    {
        get => _allowRendering;
        set
        {
            if (_allowRendering == value)
                return;

            _allowRendering = value;

            if (value)
                Invalidate();
        }
    }

    // Keep an empty native extent for presentation even when WPF still reports the previous layout.
    private Size SurfaceSize
    {
        get
        {
            if (_windowHandle == IntPtr.Zero || !GetClientRect(_windowHandle, out var rect))
                return Size.Empty;

            return new Size(rect.Right, rect.Bottom);
        }
    }

    /// <summary>Gets the client area in device pixels, as the native child window reports it.</summary>
    public Size ClientSize
    {
        get
        {
            // The native window is the authority: DPI arithmetic on a not yet fully hosted element can lag behind it.
            var size = SurfaceSize;

            if (size.Width > 0 && size.Height > 0)
                return size;

            var dpi = VisualTreeHelper.GetDpi(this);
            return new Size(Math.Max(1, (int)Math.Round(ActualWidth * dpi.DpiScaleX)), Math.Max(1, (int)Math.Round(ActualHeight * dpi.DpiScaleY)));
        }
    }

    /// <summary>Gets the client bounds in device pixels.</summary>
    public Rectangle ClientRectangle => new(Point.Empty, ClientSize);

    /// <summary>Gets the surface width in device pixels for camera and picking calculations.</summary>
    public new int Width => ClientSize.Width;

    /// <summary>Gets the surface height in device pixels for camera and picking calculations.</summary>
    public new int Height => ClientSize.Height;

    /// <summary>Gets whether the owning WPF window is active.</summary>
    public bool IsOwnerActive => Window.GetWindow(this)?.IsActive == true;

    protected virtual Vector4 ClearColor => new(0.392f, 0.584f, 0.929f, 1.0f);

    public RenderingPanel()
    {
        Focusable = true;
        Loaded += (_, _) => Invalidate();
        IsEnabledChanged += OnInputAvailabilityChanged;
        IsVisibleChanged += OnInputAvailabilityChanged;
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
                Invalidate();
        };
    }

    private void OnInputAvailabilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_disposing || (bool)e.NewValue)
            return;

        CancelPointer();
        _eatCharMessages = false;
        OnLostFocus(EventArgs.Empty);
    }

    protected IRhiDevice SharedGraphicsDevice => ViewportDevice.Get(Dispatcher);

    /// <summary>Uses the shared graphics device and records the viewport inside its render pass.</summary>
    public void InitializeSurface(IRhiDevice device, Action<ICommandList> draw)
    {
        ReleaseSurface();
        _graphicsDevice = device;
        _drawCommands = draw;
        ClearRenderingError();
        Invalidate();
    }

    private void ReleaseSurface()
    {
        _surface?.Dispose();
        _surface = null;
    }

    protected virtual bool Antialias => true;

    private int RequestedSamples => Antialias ? _graphicsDevice?.SampleCount ?? 1 : 1;

    // Defer native allocations until a visible frame needs the latest client size.
    private bool SynchronizeSurface()
    {
        if (_windowHandle == IntPtr.Zero || _graphicsDevice is null)
            return false;

        int samples = RequestedSamples;

        if (_surface is not null && _surfaceSamples == samples && !_resizePending)
            return false;

        var size = SurfaceSize;
        _resizePending = false;

        if (size.Width <= 0 || size.Height <= 0)
        {
            _surface?.Resize(size.Width, size.Height);
            return false;
        }

        if (_surface is not null && _surfaceSamples == samples)
        {
            if (_surface.Width == size.Width && _surface.Height == size.Height)
                return false;

            _surface.Resize(size.Width, size.Height);
            return true;
        }

        ReleaseSurface();
        _surfaceSamples = samples;
        var description = new SwapchainDesc(_windowHandle, GetModuleHandle(null), size.Width, size.Height,
            Format.B8G8R8A8_UNorm, Format.D24_UNorm_S8_UInt, samples: samples);
        _surface = new RenderSurface(_graphicsDevice, description);
        return true;
    }

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? name);

    protected override HandleRef BuildWindowCore(HandleRef hwndParent)
    {
        _windowHandle = CreateWindowEx(0, "static", string.Empty, ChildWindowStyle,
            0, 0, Width, Height, hwndParent.Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (_windowHandle == IntPtr.Zero)
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());

        try
        {
            RegisterDropTarget();
            Invalidate();
            return new HandleRef(this, _windowHandle);
        }
        catch
        {
            ReleaseSurface();
            RevokeDropTarget();
            DestroyWindow(_windowHandle);
            _windowHandle = IntPtr.Zero;
            throw;
        }
    }

    protected override void DestroyWindowCore(HandleRef hwnd)
    {
        CancelPointer();
        _mouseInside = false;
        RevokeDropTarget();
        ReleaseSurface();
        DestroyWindow(hwnd.Handle);
        _windowHandle = IntPtr.Zero;
    }

    /// <summary>
    /// Queues one frame for the next composition tick, combining repeated invalidations. Native mouse input is delivered
    /// after dispatcher work, so rendering at a dispatcher priority would draw a frame per mouse event with no frame cap.
    /// </summary>
    public virtual void Invalidate()
    {
        _retryAllowed = true;
        QueueFrame();
    }

    private void QueueFrame()
    {
        if (_disposing || !AllowRendering || !IsVisible || _renderPending)
            return;

        _renderPending = true;
        CompositionTarget.Rendering += OnCompositionRendering;
    }

    private void OnCompositionRendering(object? sender, EventArgs e)
    {
        if (!_renderPending)
        {
            CompositionTarget.Rendering -= OnCompositionRendering;
            return;
        }

        // Stay subscribed until the display refresh interval has passed, so a flood of invalidations cannot out-run the monitor.
        var now = _frameClock.Elapsed;

        if (now - _lastFrame < DisplayRefresh.MinFrameInterval)
            return;

        CompositionTarget.Rendering -= OnCompositionRendering;
        _renderPending = false;
        _lastFrame = now;
        bool allowRetry = _retryAllowed;
        _retryAllowed = false;

        RenderFrame(allowRetry);
    }

    private void RenderFrame(bool allowRetry = false)
    {
        if (_disposing || !AllowRendering || !IsVisible || RenderingError is not null)
            return;

        try
        {
            SynchronizeSurface();

            if (_surface is null || _surface.Width <= 0 || _surface.Height <= 0 || _drawCommands is null)
                return;

            // A resize can invalidate presentation after the last input event. Retry once on the next tick.
            if (!_surface.Draw(ClearColor, _drawCommands) && allowRetry)
                QueueFrame();
        }
        catch (Exception exception)
        {
            ReportRenderingError(exception);
        }
    }

    protected virtual void OnResize(EventArgs e)
    {
        _resizePending = true;

        if (_disposing || !AllowRendering || !IsVisible || _graphicsDevice is null || RenderingError is not null)
            return;

        try
        {
            // Present active resizes synchronously to avoid a frame of stale content.
            if (SynchronizeSurface())
                RenderFrame();

            Invalidate();
        }
        catch (Exception exception)
        {
            ReportRenderingError(exception);
        }
    }

    protected virtual void OnSizeChanged(EventArgs e) { }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        OnResize(EventArgs.Empty);
        OnSizeChanged(EventArgs.Empty);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        OnResize(EventArgs.Empty);
    }

    /// <summary>Gets the mouse movement normalized by the viewport height.</summary>
    public Vector2 Delta(Point currentPosition, Point previousMousePosition)
        => ViewportMotion.Calculate(currentPosition, previousMousePosition, ClientSize, wrap: false).Delta;

    /// <summary>Wraps the cursor at the viewport edges while preserving camera movement.</summary>
    public Vector2 WarpMouseCursor(Point currentPosition, Point previousMousePosition)
    {
        var motion = ViewportMotion.Calculate(currentPosition, previousMousePosition, ClientSize, wrap: true);

        if (motion.Position != currentPosition)
            PointerState.ScreenPosition = PointToScreen(motion.Position);

        return motion.Delta;
    }

    protected override void Dispose(bool disposing)
    {
        _disposing = true;
        CompositionTarget.Rendering -= OnCompositionRendering;
        _renderPending = false;
        if (disposing)
        {
            ReleaseSurface();
        }

        base.Dispose(disposing);
    }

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
    private static extern bool GetClientRect(IntPtr window, out NativeRect rect);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(int extendedStyle, string className, string windowName, int style,
        int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyWindow(IntPtr window);
}
