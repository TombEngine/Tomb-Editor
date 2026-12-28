#nullable enable

using ICommandList = TombLib.Rendering.Graphics.Rhi.ICommandList;
using RenderingPanel = TombLib.WPF.Controls.Rendering.RenderingPanel;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Numerics;
using TombLib;
using TombLib.Graphics;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Text;
using TombLib.Rendering.Preview;
using TombLib.Utils;
using TombLib.WPF.Controls.Rendering;

namespace WadTool.Controls;

public class PanelRenderingSkeleton : RenderingPanel
{
    /// <summary>Raised when a click in the view selected another bone, or none.</summary>
    public event EventHandler? BonePicked;

    /// <summary>Raised after the gizmo moved the offset of the selected bone.</summary>
    public event EventHandler? BoneOffsetMoved;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ArcBallCamera Camera { get; set; } = new ArcBallCamera(new Vector3(0.0f, 256.0f, 0.0f), 0, 0, -(float)Math.PI / 2, (float)Math.PI / 2, 2048.0f, 100, 1000000, (float)Math.PI / 4.0f);
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Configuration Configuration { get; set; } = new();
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool DrawGrid { get; set; } = true;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool DrawGizmo
    {
        get => _drawGizmo;
        set
        {
            if (_drawGizmo == value)
                return;

            _drawGizmo = value;
            ResetGizmoInteraction();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Vector3 StaticPosition { get; set; } = Vector3.Zero;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Vector3 StaticRotation { get; set; } = Vector3.Zero;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public float StaticScale { get; set; } = 1.0f;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public List<WadMeshBoneNode> Skeleton { get; set; } = [];
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public WadMeshBoneNode? SelectedNode
    {
        get => _selectedNode;
        set
        {
            if (ReferenceEquals(_selectedNode, value))
                return;

            _selectedNode = value;
            ResetGizmoInteraction();
        }
    }

    internal Vector3 SelectedCenter => SelectedNode is { } node ? GetCenter(node, node.GlobalTransform) : Vector3.Zero;

    private Matrix4x4 GetDisplayedTransform(WadMeshBoneNode node)
    {
        return _displayedTransforms.GetValueOrDefault(node, node.GlobalTransform);
    }

    private PickingResultGizmo? PickGizmo(GizmoSkeletonEditor gizmo, WadMeshBoneNode node, Ray ray)
    {
        var displayed = GetDisplayedTransform(node);

        if (displayed == node.GlobalTransform)
            return gizmo.DoPicking(ray);

        return gizmo.PickAtDisplayedPosition(ray, SelectedCenter, GetCenter(node, displayed));
    }

    private Vector3 GetCenter(WadMeshBoneNode node, Matrix4x4 transform)
    {
        if (node.DisplayMesh is null)
            return Vector3.Zero;

        if (_viewport is not null && _viewport.Objects.TryGetMeshBounds(node.DisplayMesh, out var bounds))
            return Vector3.Transform(bounds.Center, transform);

        return Vector3.Transform(node.DisplayMesh.BoundingBox.Center, transform);
    }

    public Matrix4x4 GizmoTransform
    {
        get
        {
            return Matrix4x4.CreateScale(StaticScale) *
                   Matrix4x4.CreateFromYawPitchRoll(StaticRotation.Y, StaticRotation.X, StaticRotation.Z) *
                   Matrix4x4.CreateTranslation(StaticPosition);
        }
    }

    // General state: the game version of the wad of the moveable, which decides how the vertex colours are lit
    private TRVersion.Game? _gameVersion;
    private readonly Dictionary<WadMeshBoneNode, Matrix4x4> _displayedTransforms = new();
    private WadViewportRenderer? _viewport;

    // Interaction state
    private bool _drawGizmo = true;
    private WadMeshBoneNode? _selectedNode;
    private GizmoSkeletonEditor? _gizmo;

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
            _gizmo = new GizmoSkeletonEditor(this);
            InitializeSurface(device, commands => DrawSkeleton(commands, viewport));
        }
        catch
        {
            _viewport?.Dispose();
            _viewport = null;
            _gizmo = null;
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

    private void DrawSkeleton(ICommandList commands, WadViewportRenderer viewport)
    {
        var size = ClientSize;
        var viewProjection = Camera.GetViewProjectionMatrix(size.Width, size.Height);
        viewport.Begin();
        viewport.Objects.UseVertexLuminance = _gameVersion is { } version && !EngineSpec.OfOrUnknown(version).Wads.HasVertexColors;

        _displayedTransforms.Clear();

        foreach (var node in Skeleton)
        {
            _displayedTransforms[node] = node.GlobalTransform;

            if (node.DisplayMesh is { Polys.Count: > 0 } mesh)
                viewport.Objects.QueueLitMesh(mesh, node.GlobalTransform);
        }

        viewport.Objects.FlushMeshBatch(commands, viewProjection);

        if (DrawGrid)
            viewport.Lines.AddGrid(Vector3.Zero, 8);

        if (SelectedNode is { } selected)
        {
            if (viewport.Objects.TryGetMeshBounds(selected.DisplayMesh, out var bounds))
                viewport.Lines.AddBox(bounds, selected.GlobalTransform, 0xFF00FF00);

            var anchor = SelectedCenter - Vector3.UnitY * 128.0f;

            // The words about the drag have a line of their own, because the view of the first size is narrower than both together.
            string moved = GizmoDragText.Moved(_gizmo).Trim();
            string label = $"Name: {selected.Bone.Name}\nLocal offset: {selected.Bone.Translation}{(moved.Length == 0 ? string.Empty : "\n" + moved)}";

            viewport.AddLabel(TextLabel.World(label, anchor, Vector4.One, true, Vector2.Zero, staysInView: true));
        }

        var gizmo = DrawGizmo && SelectedNode is not null ? _gizmo : null;
        viewport.LabelFont = RenderingDpi.GetOverlayFont(this, Configuration.Rendering3D_FontName, Configuration.Rendering3D_FontSize, Configuration.Rendering3D_FontIsBold);
        viewport.DrawOverlays(commands, viewProjection, size.Width, size.Height, gizmo);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        ClearGizmoHover(_gizmo);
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

    internal void OnBoneOffsetMoved()
        => BoneOffsetMoved?.Invoke(this, EventArgs.Empty);

    protected override void OnMouseDown(PointerEventArgs e)
    {
        base.OnMouseDown(e);

        // Nothing is picked before the panel is initialized for the wad of its moveable.
        if (e.Button != PointerButtons.Left || _gameVersion is null || _viewport is null)
            return;

        var ray = _viewport.GetPointerRay(Camera, ClientSize, e.X, e.Y, out _);

        if (DrawGizmo && SelectedNode is not null && _gizmo is not null && PickGizmo(_gizmo, SelectedNode, ray) is { } hit)
        {
            _gizmo.ActivateGizmo(hit);
            Invalidate();
            return;
        }

        WadMeshBoneNode? nearest = null;
        float distance = float.PositiveInfinity;

        foreach (var node in Skeleton)
        {
            if (node.DisplayMesh is not null && _viewport.Objects.TryPickMesh(node.DisplayMesh, GetDisplayedTransform(node), ray, ref distance))
                nearest = node;
        }

        SelectedNode = nearest;
        BonePicked?.Invoke(this, EventArgs.Empty);
        Invalidate();
    }

    protected override void OnMouseMove(PointerEventArgs e)
    {
        base.OnMouseMove(e);

        if (DrawGizmo && SelectedNode is not null && _gizmo is not null && e.Button is not (PointerButtons.Right or PointerButtons.Middle))
        {
            var ray = _viewport.GetPointerRay(Camera, ClientSize, e.X, e.Y, out var viewProjection);
            bool hover = _gizmo.GizmoUpdateHoverEffect(PickGizmo(_gizmo, SelectedNode, ray));

            if (_gizmo.MouseMoved(viewProjection, ray) || hover)
                Invalidate();
        }

        if (e.Button == PointerButtons.Right || e.Button == PointerButtons.Middle)
        {
            var delta = NavigationDelta(e.Location);
            ViewportMotion.Navigate(Camera, delta, e.Button, ModifierKeys, Configuration.RenderingItem_NavigationSpeedMouseRotate,
                Configuration.RenderingItem_NavigationSpeedMouseZoom, Configuration.RenderingItem_NavigationSpeedMouseTranslate);

            Invalidate();
        }
    }

    protected override void OnMouseUp(PointerEventArgs e)
    {
        base.OnMouseUp(e);

        if (e.Button == PointerButtons.Left)
            EndGizmoDrag();
    }

    protected override void OnPointerCanceled() => EndGizmoDrag();

    private void ResetGizmoInteraction()
    {
        CancelGizmoDrag(_gizmo);
        Invalidate();
    }

    private void EndGizmoDrag()
    {
        if (_gizmo?.MouseUp() == true)
            Invalidate();
    }

    public void UpdateModel()
    {
        _viewport?.Objects.InvalidateAll();
        Invalidate();
    }
}
