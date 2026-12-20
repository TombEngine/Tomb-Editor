using System;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Windows.Threading;
using TombLib.Graphics;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Preview;
using TombLib.Wad;
using TombLib.WPF.Input;

namespace TombLib.WPF.Controls.Rendering;

/// <summary>Renders animated WAD previews and imported geometry within a native WPF viewport.</summary>
public abstract class PanelItemPreview : RenderingPanel
{
    private const float RotationSpeed = 0.005f;
    private const float RotationStep = 0.000125f;
    private const double TickSeconds = 0.015;
    private const double SpriteFrameSeconds = 0.3;
    private const double MaxTickSeconds = 0.1;
    private readonly DispatcherTimer _animationTimer = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
    private WadObjectPreviewRenderer? _preview;
    private IWadObject? _currentObject;
    private bool _animatePreview = true;
    private int _currentFrame;
    private readonly Stopwatch _tickClock = Stopwatch.StartNew();
    private TimeSpan _lastTick;
    private TimeSpan _frameElapsed;
    private float _rotationFactor;
    private float _lastX;
    private float _lastY;

    /// <summary>Gets or sets the object displayed by this viewport.</summary>
    public IWadObject? CurrentObject
    {
        get => _currentObject;
        set
        {
            if (_currentObject != value)
                _currentFrame = 0;

            _currentObject = value;
            _animationTimer.IsEnabled = value is WadSpriteSequence { Sprites.Count: > 0 } || (ValidObject(value) && AnimatePreview);
            Invalidate();
        }
    }

    /// <summary>Gets or sets the preview camera.</summary>
    public ArcBallCamera Camera { get; set; } = new(new Vector3(0.0f, 256.0f, 0.0f), 0.0f, 0.0f,
        -(float)Math.PI / 2.0f, (float)Math.PI / 2.0f, 2048.0f, 100.0f, 1000000.0f, (float)Math.PI / 4.0f);

    /// <summary>Gets or sets whether alpha-blended object surfaces are rendered.</summary>
    public bool DrawTransparency { get; set; }

    /// <summary>Gets or sets whether the preview rotates automatically.</summary>
    public bool AnimatePreview
    {
        get => _animatePreview;
        set
        {
            _animatePreview = value;
            _animationTimer.IsEnabled = CurrentObject is WadSpriteSequence || (value && ValidObject(CurrentObject));
            _rotationFactor = 0.0f;
        }
    }

    public abstract float FieldOfView { get; }
    public abstract float NavigationSpeedMouseWheelZoom { get; }
    public abstract float NavigationSpeedMouseZoom { get; }
    public abstract float NavigationSpeedMouseTranslate { get; }
    public abstract float NavigationSpeedMouseRotate { get; }
    public abstract bool ReadOnly { get; }

    protected PanelItemPreview()
    {
        _animationTimer.Tick += OnAnimationTick;
    }

    /// <summary>Uses the shared graphics device of the owning dispatcher.</summary>
    public void InitializePreview() => InitializePreview(SharedGraphicsDevice);

    /// <summary>Initializes an interactive preview on the supplied shared graphics device.</summary>
    public void InitializePreview(IRhiDevice device)
    {
        _preview?.Dispose();
        _preview = new WadObjectPreviewRenderer(device);
        InitializeSurface(device, DrawPreview);
        ResetCamera();
    }

    private void DrawPreview(ICommandList commands)
    {
        if (_preview is null || CurrentObject is not { } current || !ValidObject(current))
            return;

        var size = ClientSize;

        if (current is WadSpriteSequence sequence)
        {
            if (_currentFrame < sequence.Sprites.Count)
                _preview.RenderSprite(commands, sequence.Sprites[_currentFrame].Texture, size.Width, size.Height);

            return;
        }

        _preview.AlphaTest = DrawTransparency;
        _preview.Render(commands, current, Camera.GetViewProjectionMatrix(size.Width, size.Height));
    }

    /// <summary>Fits the camera to the current object.</summary>
    public void ResetCamera()
    {
        Camera = _preview is not null && CurrentObject is { } current && current is not WadSpriteSequence
            ? _preview.CreateCamera(current, FieldOfView) ?? CreateDefaultCamera()
            : CreateDefaultCamera();
    }

    private ArcBallCamera CreateDefaultCamera() => new(new Vector3(0.0f, 256.0f, 0.0f), 0.0f, 0.0f,
        -(float)Math.PI / 2.0f, (float)Math.PI / 2.0f, 2048.0f, 100.0f, 1000000.0f, FieldOfView * (float)Math.PI / 180.0f);

    /// <summary>Releases render caches for objects no longer used by the preview.</summary>
    public void GarbageCollect()
    {
        _preview?.InvalidateAll();
    }

    private static bool ValidObject(IWadObject? value) => value switch
    {
        WadMoveable moveable => moveable.Meshes.Any(mesh => mesh.VertexPositions.Count > 0),
        WadStatic staticObject => staticObject.Mesh.VertexPositions.Count > 0,
        WadSpriteSequence sequence => sequence.Sprites.Count > 0,
        ImportedGeometry => true,
        _ => false
    };

    private void OnAnimationTick(object? sender, EventArgs e)
    {
        // Motion follows the wall clock, expressed in ticks of 15 ms, so a slow or irregular tick rate does not slow it down.
        var now = _tickClock.Elapsed;
        var elapsedSeconds = Math.Min((now - _lastTick).TotalSeconds, MaxTickSeconds);
        _lastTick = now;

        if (!IsOwnerActive)
            return;

        var ticks = (float)(elapsedSeconds / TickSeconds);

        if (CurrentObject is WadSpriteSequence sequence)
        {
            _frameElapsed += TimeSpan.FromSeconds(elapsedSeconds);

            if (_frameElapsed.TotalSeconds < SpriteFrameSeconds)
                return;

            _frameElapsed = TimeSpan.Zero;
            _currentFrame = sequence.Sprites.Count > 0 ? (_currentFrame + 1) % sequence.Sprites.Count : 0;
        }
        else if (AnimatePreview && CurrentObject is not null)
        {
            _rotationFactor = Math.Min(RotationSpeed, _rotationFactor + RotationStep * ticks);
            Camera.Rotate(_rotationFactor * ticks, 0.0f);
        }
        else
        {
            return;
        }

        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (!Focused && IsOwnerActive && HoverFocus.MayTake(this))
            Focus();
    }

    protected override void OnMouseWheel(PointerEventArgs e)
    {
        base.OnMouseWheel(e);
        Camera.Zoom(-e.Delta * NavigationSpeedMouseWheelZoom);
        Invalidate();
    }

    protected override void OnMouseDown(PointerEventArgs e)
    {
        base.OnMouseDown(e);
        _lastX = e.X;
        _lastY = e.Y;
        if (CurrentObject is not WadSpriteSequence && e.Button != PointerButtons.Left)
        {
            _animationTimer.Stop();
            _rotationFactor = 0.0f;
        }
    }

    protected override void OnMouseUp(PointerEventArgs e)
    {
        base.OnMouseUp(e);
        ResumeAnimation();
    }

    protected override void OnPointerCanceled() => ResumeAnimation();

    private void ResumeAnimation()
    {
        if (CurrentObject is not WadSpriteSequence && (PressedButtons & (PointerButtons.Right | PointerButtons.Middle)) == 0)
            _animationTimer.IsEnabled = AnimatePreview && ValidObject(CurrentObject);
    }

    protected override void OnMouseMove(PointerEventArgs e)
    {
        base.OnMouseMove(e);
        if (CurrentObject is null || (e.Button != PointerButtons.Right && e.Button != PointerButtons.Middle))
            return;

        float deltaX = (e.X - _lastX) / Height;
        float deltaY = (e.Y - _lastY) / Height;
        _lastX = e.X;
        _lastY = e.Y;
        if (e.Button == PointerButtons.Right)
        {
            if (ModifierKeys.HasFlag(EditorKey.Control))
                Camera.Zoom(-deltaY * NavigationSpeedMouseZoom);
            else if (!ModifierKeys.HasFlag(EditorKey.Shift))
                Camera.Rotate(deltaX * NavigationSpeedMouseRotate, -deltaY * NavigationSpeedMouseRotate);
        }

        if ((e.Button == PointerButtons.Right && ModifierKeys.HasFlag(EditorKey.Shift)) || e.Button == PointerButtons.Middle)
            Camera.MoveCameraPlane(new Vector3(deltaX, deltaY, 0.0f) * NavigationSpeedMouseTranslate);

        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _preview?.Dispose();
            _preview = null;
            _animationTimer.Stop();
            _animationTimer.Tick -= OnAnimationTick;
        }

        base.Dispose(disposing);
    }
}
