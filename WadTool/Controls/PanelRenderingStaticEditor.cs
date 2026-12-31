#nullable enable

using ICommandList = TombLib.Rendering.Graphics.Rhi.ICommandList;
using RenderingPanel = TombLib.WPF.Controls.Rendering.RenderingPanel;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Numerics;
using System.Windows.Input;
using TombLib;
using TombLib.Graphics;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Lighting;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Text;
using TombLib.Rendering.Preview;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.ModelEditing;
using TombLib.WPF;
using TombLib.WPF.Controls.Rendering;
using WpfWindow = System.Windows.Window;

namespace WadTool.Controls;

public class PanelRenderingStaticEditor : RenderingPanel
{
    /// <summary>Raised when a click in the view selected another light, or none.</summary>
    public event EventHandler? SelectedLightChanged;

    /// <summary>Raised after the vertex colours of the static were lit again from its lights.</summary>
    public event EventHandler? LightsChanged;

    /// <summary>Raised while a gizmo is dragged, after it changed the static or its selected light.</summary>
    public event Action? GizmoMoved;

    /// <summary>Raised after the user placed or deleted a light.</summary>
    public event Action? LightListChanged;

    public enum StaticEditorAction
    {
        Normal,
        PlaceLight
    }

    /// <summary>
    /// Raised when the static position may have changed through the 3D view (gizmo drag), so the
    /// host can refresh its position fields.
    /// </summary>
    public event Action? PositionChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Configuration Configuration { get; set; } = new();
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public WadStatic Static
    {
        get => _static ?? throw new InvalidOperationException("The static has not been assigned.");
        set
        {
            if (!ReferenceEquals(_static, value))
            {
                CancelGizmoDrag(_gizmo);
                _displayedLightPositions.Clear();
                _displayedStaticPosition = null;
                _displayedGizmoLight = null;
                SelectedLight = null;
            }

            _static = value;
            UpdateMesh();
        }
    }

    private WadStatic? _static;
    private readonly Dictionary<WadLight, Vector3> _displayedLightPositions = new(ReferenceEqualityComparer.Instance);
    private Vector3? _displayedStaticPosition;
    private WadLight? _displayedGizmoLight;
    internal float GizmoScale { get; private set; } = 0.1f;
    private WadViewportRenderer? _viewport;
    private bool _lightingDirty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ArcBallCamera Camera { get; set; } = new ArcBallCamera(new Vector3(0.0f, 256.0f, 0.0f), 0, 0, -(float)Math.PI / 2, (float)Math.PI / 2, 2048.0f, 100, 1000000, (float)Math.PI / 4.0f);
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public WadLight? SelectedLight
    {
        get => _selectedLight;
        set
        {
            if (ReferenceEquals(_selectedLight, value))
                return;

            CancelGizmoDrag(_gizmoLight);
            _selectedLight = value;
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool DrawVisibilityBox { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool DrawCollisionBox { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool DrawGrid { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool DrawGizmo
    {
        get => _drawGizmo;
        set
        {
            if (_drawGizmo == value)
                return;

            CancelGizmoDrag(_gizmo);
            _drawGizmo = value;
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool DrawLights
    {
        get => _drawLights;
        set
        {
            if (_drawLights == value)
                return;

            _drawLights = value;

            if (!value)
            {
                CancelGizmoDrag(_gizmoLight);
                Action = StaticEditorAction.Normal;
            }

            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool DrawNormals { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Vector3 StaticPosition { get; set; } = Vector3.Zero;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Vector3 StaticRotation { get; set; } = Vector3.Zero;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Vector3 StaticScale { get; set; } = Vector3.One;

    /// <summary>Gets or sets a value indicating whether a scale handle changes all three factors by the same ratio.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool KeepProportions { get; set; } = true;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public StaticEditorAction Action { get; set; }

    /// <summary>Gets what the gizmo did to the static so far, which its mesh gets when the editor saves it.</summary>
    internal MeshTransform StaticTransform => new(StaticScale, StaticRotation, StaticPosition);
    public Matrix4x4 GizmoTransform => StaticTransform.Vertices;

    // The game version of the wad of the static, which decides how the vertex colours are lit
    private TRVersion.Game? _gameVersion;

    // Interaction state
    private bool _drawGizmo;
    private bool _drawLights;
    private WadLight? _selectedLight;
    private GizmoStaticEditor? _gizmo;
    private GizmoStaticEditorLight? _gizmoLight;

    public void InitializeRendering(Configuration configuration, TRVersion.Game gameVersion)
    {
        if (LicenseManager.UsageMode != LicenseUsageMode.Runtime)
            return;

        _gameVersion = gameVersion;
        Configuration = configuration;

        try
        {
            var device = SharedGraphicsDevice;
            var viewport = new WadViewportRenderer(device);
            _viewport = viewport;
            _gizmo = new GizmoStaticEditor(this);
            _gizmoLight = new GizmoStaticEditorLight(this);
            InitializeSurface(device, commands => DrawStatic(commands, viewport));
        }
        catch
        {
            _viewport?.Dispose();
            _viewport = null;
            _gizmo = null;
            _gizmoLight = null;
            throw;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _viewport?.Dispose();

        base.Dispose(disposing);
    }

    protected override bool Antialias => Configuration.RenderingItem_Antialias;

    protected override Vector4 ClearColor => Configuration.RenderingItem_BackgroundColor;

    private void DrawStatic(ICommandList commands, WadViewportRenderer viewport)
    {
        if (_static is null)
            return;

        var size = ClientSize;
        var viewProjection = Camera.GetViewProjectionMatrix(size.Width, size.Height);
        var world = GizmoTransform;
        viewport.Begin();
        viewport.Objects.UseVertexLuminance = _gameVersion is { } version && !EngineSpec.OfOrUnknown(version).Wads.HasVertexColors;

        if (_lightingDirty)
        {
            viewport.Objects.UpdateDeformation(commands, Static.Mesh, colorsOnly: true);
            _lightingDirty = false;
        }

        viewport.Objects.QueueLitMesh(Static.Mesh, world);
        viewport.Objects.FlushMeshBatch(commands, viewProjection);

        if (DrawGrid)
            viewport.Lines.AddGrid(Vector3.Zero, 8);

        // Lines do not write depth, so the last box wins where the two boxes share edges: the visibility box, as in the classic renderer.
        if (DrawCollisionBox)
            viewport.Lines.AddBox(Static.CollisionBox, Matrix4x4.Identity, 0xFF00FF00);

        if (DrawVisibilityBox)
            viewport.Lines.AddBox(Static.VisibilityBox, Matrix4x4.Identity, 0xFFFF0000);

        _displayedStaticPosition = DrawGizmo ? world.Translation : null;
        _displayedGizmoLight = DrawLights ? SelectedLight : null;
        _displayedLightPositions.Clear();

        if (DrawLights)
        {
            foreach (var light in Static.Lights)
            {
                _displayedLightPositions[light] = light.Position;
                viewport.Lines.AddWireSphere(light.Position, 128.0f, UnitSphere.LightMarker, 0xFF00FFFF);

                if (light == SelectedLight)
                    viewport.Lines.AddWireSphere(light.Position, light.Radius * Level.SectorSizeUnit, UnitSphere.Range, 0xFF00FF00);
            }
        }

        if (DrawNormals)
            AddNormals(viewport.Lines, Static.Mesh, StaticTransform);

        viewport.AddLabel(TextLabel.Screen(GetTransformText(), new Vector2(10.0f), Vector4.One, true, Vector2.Zero));
        viewport.LabelFont = RenderingDpi.GetOverlayFont(this, Configuration.Rendering3D_FontName, Configuration.Rendering3D_FontSize, Configuration.Rendering3D_FontIsBold);
        viewport.DrawOverlays(commands, viewProjection, size.Width, size.Height,
            DrawGizmo ? _gizmo : null, DrawLights && SelectedLight is not null ? _gizmoLight : null);
    }

    private static void AddNormals(LinePrimitiveRenderer lines, WadMesh mesh, MeshTransform transform)
    {
        var world = transform.Vertices;
        var normals = transform.Normals;
        float length = 32.0f * ScaleFactors.GetMean(transform.Scale);
        int count = Math.Min(mesh.VertexNormals.Count, mesh.VertexPositions.Count);

        for (int i = 0; i < count; i++)
        {
            var normal = mesh.VertexNormals[i];

            if (normal.LengthSquared() <= 0.0f)
                continue;

            var start = Vector3.Transform(mesh.VertexPositions[i], world);
            var direction = Vector3.Normalize(Vector3.TransformNormal(normal, normals));
            lines.AddLine(start, start + direction * length, uint.MaxValue, uint.MaxValue);
        }
    }

    // The value that a handle drags tells how far it has come since the press.
    internal string GetTransformText()
    {
        string scale = ScaleFactors.IsUniform(StaticScale) ? $"{StaticScale.X}" : $"{StaticScale}";

        string text = $"Position: {StaticPosition}{GizmoDragText.Moved(_gizmo)}"
            + $"\nRotation: {StaticRotation * (float)(180 / Math.PI)}{GizmoDragText.Turned(_gizmo)}"
            + $"\nScale: {scale}{GizmoDragText.Scaled(_gizmo, !KeepProportions)}";

        if (SelectedLight is { } light && _gizmoLight?.Drag is { } drag)
            text += drag.IsMove ? $"\nLight position: {light.Position}{GizmoDragText.Moved(_gizmoLight)}" : $"\nLight radius: {light.Radius:0.##}{GizmoDragText.Scaled(_gizmoLight)}";

        return text;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        ClearGizmoHover(_gizmo);
        ClearGizmoHover(_gizmoLight);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        FocusOnHover();
    }

    protected override void OnMouseWheel(PointerEventArgs e)
    {
        base.OnMouseWheel(e);

        Camera.Zoom(-e.Delta * Configuration.RenderingItem_NavigationSpeedMouseWheelZoom);
        Invalidate();
    }

    private void PlaceLight(Ray ray)
    {
        if (DrawLights && Collision.RayIntersectsPlane(ray, new Plane(Vector3.UnitY, 0.0f), out Vector3 point))
            PlaceLight(point);
    }

    internal void PlaceLight(Vector3 point)
    {
        Static.Lights.Add(new WadLight(point, 1.0f, 0.5f));
        Action = StaticEditorAction.Normal;
        UpdateLights();
        LightListChanged?.Invoke();
    }

    public void DeleteLight(WadLight light)
    {
        if (UserDialogs.Show(WpfWindow.GetWindow(this).GetWin32Window(), "Do you really want to delete this light?", "Confirm delete",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes)
        {
            Static.Lights.Remove(light);
            SelectedLight = null;
            UpdateLights();
            LightListChanged?.Invoke();
        }
    }

    protected override void OnMouseDown(PointerEventArgs e)
    {
        base.OnMouseDown(e);

        if (_static is null || _gizmo is null || _gizmoLight is null)
            return;

        var ray = _viewport.GetPointerRay(Camera, ClientSize, e.X, e.Y, out _);

        if (e.Button == PointerButtons.Left)
        {
            if (Action != StaticEditorAction.PlaceLight)
            {
                if (DrawGizmo)
                {
                    var result = PickGizmo(_gizmo, ray);
                    if (result is not null)
                    {
                        _gizmo.ActivateGizmo(result);
                        Invalidate();
                        return;
                    }
                }

                if (!DrawLights)
                    return;

                if (SelectedLight is not null)
                {
                    var result = PickGizmo(_gizmoLight, ray);
                    if (result is not null)
                    {
                        _gizmoLight.ActivateGizmo(result);
                        Invalidate();
                        return;
                    }
                }

                WadLight? nearest = null;
                float minDistance = float.MaxValue;

                foreach (var light in Static.Lights)
                {
                    if (!_displayedLightPositions.TryGetValue(light, out var position))
                        continue;

                    if (Collision.RayIntersectsSphere(ray, new BoundingSphere(position, 128.0f), out float distance) && distance < minDistance)
                    {
                        minDistance = distance;
                        nearest = light;
                    }
                }

                SelectedLight = nearest;
                SelectedLightChanged?.Invoke(this, EventArgs.Empty);
            }
            else
            {
                PlaceLight(ray);
            }
        }

        Invalidate();
    }

    protected override void OnKeyDown(EditorKeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (e.KeyCode == EditorKey.Escape)
        {
            Action = StaticEditorAction.Normal;
            e.Handled = true;
        }
        else if (e.KeyCode == EditorKey.Delete && DrawLights && SelectedLight is not null)
        {
            DeleteLight(SelectedLight);
            e.Handled = true;
        }
    }

    protected override void OnMouseMove(PointerEventArgs e)
    {
        base.OnMouseMove(e);

        if (_static is not null && e.Button is not (PointerButtons.Right or PointerButtons.Middle))
        {
            var ray = _viewport.GetPointerRay(Camera, ClientSize, e.X, e.Y, out var viewProjection);

            if (DrawGizmo && _gizmo is not null)
                UpdateGizmo(_gizmo, ray, viewProjection);

            if (DrawLights && SelectedLight is not null && _gizmoLight is not null)
                UpdateGizmo(_gizmoLight, ray, viewProjection);
        }

        if (Action == StaticEditorAction.Normal)
            Cursor = Cursors.Arrow;
        else
            Cursor = Cursors.Cross;

        if (e.Button == PointerButtons.Right || e.Button == PointerButtons.Middle)
        {
            var delta = NavigationDelta(e.Location);
            ViewportMotion.Navigate(Camera, delta, e.Button, ModifierKeys, Configuration.RenderingItem_NavigationSpeedMouseRotate,
                Configuration.RenderingItem_NavigationSpeedMouseZoom, Configuration.RenderingItem_NavigationSpeedMouseTranslate);

            Invalidate();
        }

        PositionChanged?.Invoke();
    }

    private PickingResultGizmo? PickGizmo(BaseGizmo gizmo, Ray ray)
    {
        if (gizmo == _gizmoLight)
        {
            if (SelectedLight is not { } light || !ReferenceEquals(light, _displayedGizmoLight) || !_displayedLightPositions.TryGetValue(light, out var position))
                return null;

            return gizmo.PickAtDisplayedPosition(ray, light.Position, position);
        }

        if (_displayedStaticPosition is not { } displayed)
            return null;

        return gizmo.PickAtDisplayedPosition(ray, StaticPosition, displayed);
    }

    private void UpdateGizmo(BaseGizmo gizmo, Ray ray, Matrix4x4 viewProjection)
    {
        bool hover = gizmo.GizmoUpdateHoverEffect(PickGizmo(gizmo, ray));

        if (gizmo.MouseMoved(viewProjection, ray))
            OnGizmoMoved();
        else if (!hover)
            return;

        Invalidate();
    }

    internal void OnGizmoMoved()
        => GizmoMoved?.Invoke();

    protected override void OnMouseUp(PointerEventArgs e)
    {
        base.OnMouseUp(e);

        if (e.Button == PointerButtons.Left)
            EndGizmoDrag();
    }

    protected override void OnPointerCanceled() => EndGizmoDrag();

    private void EndGizmoDrag()
    {
        if (_gizmo?.MouseUp() == true)
            Invalidate();

        if (_gizmoLight?.MouseUp() == true)
            Invalidate();

        PositionChanged?.Invoke();
    }

    public void UpdateLights()
    {
        StaticLighting.Apply(Static, GizmoTransform, StaticTransform.Normals);

        _lightingDirty = true;
        LightsChanged?.Invoke(this, EventArgs.Empty);
        Invalidate();
    }

    public void UpdateMesh()
    {
        _lightingDirty = false;
        var mesh = Static.Mesh;
        GizmoScale = mesh.VertexPositions.Count == 0 ? 0.1f : Math.Max(mesh.CalculateBoundingSphere().Radius / (Level.SectorSizeUnit * 2), 0.1f);
        _viewport?.Objects.InvalidateAll();
        Invalidate();
    }
}
