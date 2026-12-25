using System;
using System.Diagnostics;
using System.Numerics;
using System.Windows;
using System.Windows.Threading;
using TombLib.Graphics;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Preview;
using TombLib.Wad;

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
    private float _rotationFactor;

    /// <summary>Gets or sets the object displayed by this viewport.</summary>
    public IWadObject? CurrentObject
    {
        get => _currentObject;
        set
        {
            if (!ReferenceEquals(_currentObject, value))
            {
                _animationTimer.Stop();
                _currentFrame = 0;

                if (value is null)
                    _preview?.InvalidateAll();
                else
                    _preview?.ClearObjectGeometry();
            }

            _currentObject = value;
            UpdateAnimation();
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
            if (_animatePreview == value)
                return;

            _animatePreview = value;
            _rotationFactor = 0.0f;
            UpdateAnimation();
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
        IsVisibleChanged += OnPreviewVisibilityChanged;
    }

    /// <summary>Uses the shared graphics device of the owning dispatcher.</summary>
    public void InitializePreview() => InitializePreview(SharedGraphicsDevice);

    /// <summary>Initializes an interactive preview on the supplied shared graphics device.</summary>
    public void InitializePreview(IRhiDevice device)
    {
        _preview?.Dispose();
        _preview = new WadObjectPreviewRenderer(device) { SingleObjectPreview = true };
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
            if (_currentFrame < sequence.Sprites.Count && sequence.Sprites[_currentFrame].Texture is { } texture)
                _preview.RenderSprite(commands, texture, size.Width, size.Height);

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

        Invalidate();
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
        WadMoveable moveable => moveable.Skin is { VertexPositions.Count: > 0 } ||
            moveable.Bones.Exists(static bone => bone.Mesh is { VertexPositions.Count: > 0 }),
        WadStatic staticObject => staticObject.Mesh is { VertexPositions.Count: > 0 },
        WadSpriteSequence sequence => sequence.Sprites.Count > 0,
        ImportedGeometry => true,
        _ => false
    };

    private void OnPreviewVisibilityChanged(object sender, DependencyPropertyChangedEventArgs args) => UpdateAnimation();

    private void UpdateAnimation()
    {
        var sequence = CurrentObject as WadSpriteSequence;

        if (sequence is not null && _currentFrame >= sequence.Sprites.Count)
            _currentFrame = 0;

        bool navigating = (PressedButtons & (PointerButtons.Right | PointerButtons.Middle)) != 0;

        bool animate = sequence is null ? AnimatePreview && !navigating : sequence.Sprites.Count > 1;

        if (!IsVisible || !animate || !ValidObject(CurrentObject))
        {
            _animationTimer.Stop();
            return;
        }

        if (_animationTimer.IsEnabled)
            return;

        _lastTick = _tickClock.Elapsed;
        _animationTimer.Interval = TimeSpan.FromSeconds(sequence is null ? TickSeconds : SpriteFrameSeconds);
        _animationTimer.Start();
    }

    private void OnAnimationTick(object? sender, EventArgs e)
    {
        var now = _tickClock.Elapsed;
        var elapsedSeconds = Math.Min((now - _lastTick).TotalSeconds, MaxTickSeconds);
        _lastTick = now;

        if (!IsOwnerActive || !AllowRendering)
            return;

        if (CurrentObject is WadSpriteSequence sequence)
        {
            if (sequence.Sprites.Count <= 1)
            {
                _animationTimer.Stop();
                _currentFrame = 0;
            }
            else
            {
                _currentFrame = (_currentFrame + 1) % sequence.Sprites.Count;
            }
        }
        else
        {
            var ticks = (float)(elapsedSeconds / TickSeconds);
            _rotationFactor = Math.Min(RotationSpeed, _rotationFactor + RotationStep * ticks);
            Camera.Rotate(_rotationFactor * ticks, 0.0f);
        }

        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        FocusOnHover();
    }

    protected override void OnMouseWheel(PointerEventArgs e)
    {
        base.OnMouseWheel(e);
        ZoomCamera(e.Delta);
    }

    protected override void OnMouseDown(PointerEventArgs e)
    {
        base.OnMouseDown(e);

        if (CurrentObject is not WadSpriteSequence && e.Button != PointerButtons.Left)
        {
            _animationTimer.Stop();
            _rotationFactor = 0.0f;
        }
    }

    protected override void OnMouseUp(PointerEventArgs e)
    {
        base.OnMouseUp(e);
        UpdateAnimation();
    }

    protected override void OnPointerCanceled() => UpdateAnimation();

    protected override void OnMouseMove(PointerEventArgs e)
    {
        base.OnMouseMove(e);
        if (CurrentObject is null || (e.Button != PointerButtons.Right && e.Button != PointerButtons.Middle))
            return;

        NavigateCamera(NavigationDelta(e.Location), e.Button);
    }

    /// <summary>Zooms as a turn of the mouse wheel does.</summary>
    /// <param name="wheelDelta">How far the wheel was turned.</param>
    public void ZoomCamera(int wheelDelta)
    {
        Camera.Zoom(-wheelDelta * NavigationSpeedMouseWheelZoom);
        Invalidate();
    }

    /// <summary>Turns, zooms or moves the camera as a drag with a mouse button does. The modifier keys that are held choose between them.</summary>
    /// <param name="delta">The way of the mouse, as <see cref="RenderingPanel.Delta"/> gives it.</param>
    /// <param name="button">The right or the middle button.</param>
    public void NavigateCamera(Vector2 delta, PointerButtons button)
    {
        ViewportMotion.Navigate(Camera, delta, button, ModifierKeys,
            NavigationSpeedMouseRotate, NavigationSpeedMouseZoom, NavigationSpeedMouseTranslate);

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
            IsVisibleChanged -= OnPreviewVisibilityChanged;
        }

        base.Dispose(disposing);
    }
}
