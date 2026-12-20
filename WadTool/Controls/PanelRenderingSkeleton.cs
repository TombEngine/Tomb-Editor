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
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Text;
using TombLib.Rendering.Preview;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Controls.Rendering;

namespace WadTool.Controls;

public class PanelRenderingSkeleton : RenderingPanel
{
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

    internal Vector3 SelectedCenter
    {
        get
        {
            if (SelectedNode is not { } node)
                return Vector3.Zero;

            if (_viewport is not null && _viewport.Objects.TryGetMeshBounds(node.Mesh, out var bounds))
                return Vector3.Transform(bounds.Center, node.GlobalTransform);

            return node.Center;
        }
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

    // General state
    private WadToolClass? _tool;
    private readonly WadMeshPicker _picker = new();
    private WadViewportRenderer? _viewport;

    // Interaction state
    private float _lastX;
    private float _lastY;
    private bool _drawGizmo = true;
    private WadMeshBoneNode? _selectedNode;
    private GizmoSkeletonEditor? _gizmo;

    public void InitializeRendering(WadToolClass tool)
    {
        if (LicenseManager.UsageMode != LicenseUsageMode.Runtime)
            return;

        _tool = tool;
        Configuration = tool.Configuration;

        try
        {
            var device = SharedGraphicsDevice;
            var viewport = new WadViewportRenderer(device);
            _viewport = viewport;
            _gizmo = new GizmoSkeletonEditor(tool, this);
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
        viewport.Objects.UseVertexLuminance = _tool?.DestinationWad?.GameVersion is not (null or TRVersion.Game.TombEngine);

        foreach (var node in Skeleton)
        {
            if (node.Mesh is { Polys.Count: > 0 } mesh)
                viewport.Objects.QueueLitMesh(mesh, node.GlobalTransform);
        }

        viewport.Objects.FlushMeshBatch(commands, viewProjection);

        if (DrawGrid)
            viewport.Lines.AddGrid(Vector3.Zero, 8);

        if (SelectedNode is { } selected)
        {
            if (viewport.Objects.TryGetMeshBounds(selected.Mesh, out var bounds))
                viewport.Lines.AddBox(bounds, selected.GlobalTransform, 0xFF00FF00);

            var anchor = SelectedCenter - Vector3.UnitY * 128.0f;
            string label = $"Name: {selected.Bone.Name}\nLocal offset: {selected.Bone.Translation}";
            viewport.AddLabel(TextLabel.World(label, anchor, Vector4.One, true, Vector2.Zero));
        }

        var gizmo = DrawGizmo && SelectedNode is not null ? _gizmo : null;
        viewport.LabelFont = RenderingDpi.GetOverlayFont(this, Configuration.Rendering3D_FontName, Configuration.Rendering3D_FontSize, Configuration.Rendering3D_FontIsBold);
        viewport.DrawOverlays(commands, viewProjection, size.Width, size.Height, gizmo);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        // Make this control able to receive scroll and key board events...
        base.OnMouseEnter(e);
        Focus();
    }

    protected override void OnMouseWheel(PointerEventArgs e)
    {
        base.OnMouseWheel(e);

        Camera.Zoom(-e.Delta * Configuration.RenderingItem_NavigationSpeedMouseWheelZoom);
        Invalidate();
    }

    protected override void OnMouseDown(PointerEventArgs e)
    {
        base.OnMouseDown(e);
        _lastX = e.X;
        _lastY = e.Y;

        if (e.Button != PointerButtons.Left || _tool is null)
            return;

        var ray = Ray.GetPickRay(Camera, ClientSize, e.X, e.Y);

        if (DrawGizmo && SelectedNode is not null && _gizmo?.DoPicking(ray) is { } hit)
        {
            _gizmo.ActivateGizmo(hit);
            Invalidate();
            return;
        }

        WadMeshBoneNode? nearest = null;
        float distance = float.PositiveInfinity;

        foreach (var node in Skeleton)
        {
            if (node.Mesh is not null && _picker.TryPick(node.Mesh, node.GlobalTransform, ray, ref distance))
                nearest = node;
        }

        SelectedNode = nearest;
        _tool.BonePicked();
        Invalidate();
    }

    protected override void OnMouseMove(PointerEventArgs e)
    {
        base.OnMouseMove(e);

        if (DrawGizmo && SelectedNode is not null && _gizmo is not null && e.Button is not (PointerButtons.Right or PointerButtons.Middle))
        {
            var size = ClientSize;
            var ray = Ray.GetPickRay(Camera, size, e.X, e.Y);
            bool hover = _gizmo.GizmoUpdateHoverEffect(_gizmo.DoPicking(ray));

            if (_gizmo.MouseMoved(Camera.GetViewProjectionMatrix(size.Width, size.Height), ray) || hover)
                Invalidate();
        }

        if (e.Button == PointerButtons.Right || e.Button == PointerButtons.Middle)
        {
            // Use height for X coordinate because the camera FOV per pixel is defined by the height.
            float deltaX = (e.X - _lastX) / Height;
            float deltaY = (e.Y - _lastY) / Height;

            _lastX = e.X;
            _lastY = e.Y;

            if (e.Button == PointerButtons.Right)
            {
                if ((ModifierKeys & EditorKey.Control) == EditorKey.Control)
                    Camera.Zoom(-deltaY * Configuration.RenderingItem_NavigationSpeedMouseZoom);
                else if ((ModifierKeys & EditorKey.Shift) != EditorKey.Shift)
                    Camera.Rotate(deltaX * Configuration.RenderingItem_NavigationSpeedMouseRotate,
                                 -deltaY * Configuration.RenderingItem_NavigationSpeedMouseRotate);
            }
            if ((e.Button == PointerButtons.Right && (ModifierKeys & EditorKey.Shift) == EditorKey.Shift) ||
                 e.Button == PointerButtons.Middle)
                Camera.MoveCameraPlane(new Vector3(deltaX, deltaY, 0) * Configuration.RenderingItem_NavigationSpeedMouseTranslate);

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
        _gizmo?.ResetInteraction();
        Invalidate();
    }

    private void EndGizmoDrag()
    {
        if (_gizmo?.MouseUp() == true)
            Invalidate();
    }

    public void UpdateModel()
    {
        _picker.Clear();
        _viewport?.Objects.InvalidateAll();
        Invalidate();
    }
}
