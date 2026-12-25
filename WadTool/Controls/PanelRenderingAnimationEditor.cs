#nullable enable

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
using ICommandList = TombLib.Rendering.Graphics.Rhi.ICommandList;
using TombLib.Rendering.Graphics.Text;
using TombLib.Rendering.Preview;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Controls.Rendering;

namespace WadTool.Controls;

/// <summary>The mesh that the user picked in the view of the animation editor.</summary>
/// <param name="model">The pose of the model that the mesh belongs to.</param>
/// <param name="mesh">The picked mesh, or <see langword="null"/> when the click hit none.</param>
public sealed class AnimationMeshSelectedEventArgs(AnimationPose model, AnimationMesh? mesh) : EventArgs
{
    /// <summary>Gets the pose of the model that the mesh belongs to.</summary>
    public AnimationPose Model { get; } = model;

    /// <summary>Gets the picked mesh, or <see langword="null"/> when the click hit none.</summary>
    public AnimationMesh? Mesh { get; } = mesh;
}

public class PanelRenderingAnimationEditor : RenderingPanel
{
    /// <summary>Raised when a click in the view selected another mesh of the model, or none.</summary>
    public event EventHandler<AnimationMeshSelectedEventArgs>? MeshSelected;

    /// <summary>Raised when a click grabbed the gizmo.</summary>
    public event EventHandler? GizmoPicked;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Configuration Configuration { get; set; } = new();
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ArcBallCamera Camera { get; set; } = CreateCamera();
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public AnimationPose Model => _model ?? throw new InvalidOperationException("The animation model has not been initialized.");
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public AnimationPose Skin => _skinModel ?? Model;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Level? Level { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Vector3 GridPosition
    {
        get { return _gridPosition; }
        set
        {
            if (value == _gridPosition) return;
            _gridPosition = new Vector3(value.X % 4096.0f, value.Y % 4096.0f, value.Z % 4096.0f);
        }
    }
    private Vector3 _gridPosition;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public List<WadMeshBoneNode> Skeleton { get; set; } = [];
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public AnimationMesh? SelectedMesh
    {
        get { return _selectedMesh; }
        set
        {
            if (_selectedMesh != value)
            {
                ResetGizmoInteraction();
                _selectedMesh = value;
            }

            Invalidate();
        }
    }
    private AnimationMesh? _selectedMesh;

    private int SelectedBoneIndex
    {
        get
        {
            if (_editor?.ValidAnimationAndFrames != true || _model is null || _selectedMesh is null)
                return -1;

            return _model.Meshes.IndexOf(_selectedMesh);
        }
    }

    internal Vector3 GizmoPosition
    {
        get
        {
            int bone = SelectedBoneIndex;
            return bone < 0 ? Vector3.Zero : Model.AnimationTransforms[bone].Translation;
        }
    }

    /// <summary>Gets the rotation of the selected bone in the pose that is shown, with those of the bones before it.</summary>
    internal Quaternion GizmoRotation
    {
        get
        {
            int bone = SelectedBoneIndex;
            return bone < 0 ? Quaternion.Identity : Quaternion.CreateFromRotationMatrix(Model.AnimationTransforms[bone]);
        }
    }

    private Matrix4x4 GetDisplayedTransform(int bone)
    {
        return _viewport?.DisplayedViewProjection is not null ? _displayedTransforms[bone] : Model.AnimationTransforms[bone];
    }

    private PickingResultGizmo? PickGizmo(GizmoAnimationEditor gizmo, Ray ray)
    {
        int bone = SelectedBoneIndex;
        return gizmo.PickAtDisplayedPosition(ray, Model.AnimationTransforms[bone].Translation, GetDisplayedTransform(bone).Translation);
    }

    private bool CanPickGizmo => !DisablePicking && Configuration.AnimationEditor_ShowGizmo && SelectedBoneIndex >= 0;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool DisablePicking
    {
        get => _disablePicking;
        set
        {
            if (_disablePicking == value)
                return;

            _disablePicking = value;

            if (value)
                ResetGizmoInteraction();

            Invalidate();
        }
    }

    private bool _disablePicking;

    // General state
    private AnimationEditor? _editor;
    private WadMoveable? _display;
    private Matrix4x4[] _displayedTransforms = [];

    // Rendering state
    private WadViewportRenderer? _viewport;
    private GizmoAnimationEditor? _gizmo;
    private KeyFrame? _dragFrame;
    private AnimationPose? _model;
    private AnimationPose? _skinModel;

    public void InitializeRendering(AnimationEditor editor, Configuration configuration, WadMoveable? skin)
    {
        if (LicenseManager.UsageMode != LicenseUsageMode.Runtime)
            return;

        ResetCamera();

        _editor = editor;
        Configuration = configuration;
        var display = skin is null ? editor.Moveable : editor.Moveable.ReplaceDummyMeshes(skin);
        _display = display;
        _displayedTransforms = new Matrix4x4[display.Bones.Count];

        try
        {
            var device = SharedGraphicsDevice;
            _model = new AnimationPose(editor.Moveable);

            if (!ReferenceEquals(display, editor.Moveable))
                _skinModel = new AnimationPose(display);

            var viewport = new WadViewportRenderer(device);
            _viewport = viewport;
            _gizmo = new GizmoAnimationEditor(editor, this);
            InitializeSurface(device, commands => DrawAnimation(commands, display, viewport));
        }
        catch
        {
            _viewport?.Dispose();
            _viewport = null;
            _gizmo = null;
            _skinModel = null;
            throw;
        }
    }

    private static ArcBallCamera CreateCamera()
    {
        return new ArcBallCamera(new Vector3(0.0f, 256.0f, 0.0f), 0.0f, 0.0f,
            -MathF.PI / 2.0f, MathF.PI / 2.0f, 2048.0f, 100.0f, 1000000.0f, MathF.PI / 4.0f);
    }

    /// <summary>Resets the camera to its default position.</summary>
    public void ResetCamera()
    {
        Camera = CreateCamera();
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _viewport?.Dispose();

        base.Dispose(disposing);
    }

    protected override bool Antialias => Configuration.RenderingItem_Antialias;

    protected override Vector4 ClearColor => Configuration.RenderingItem_BackgroundColor;

    private void DrawAnimation(ICommandList commands, WadMoveable display, WadViewportRenderer viewport)
    {
        if (_editor is null)
            return;

        var size = ClientSize;
        var viewProjection = Camera.GetViewProjectionMatrix(size.Width, size.Height);
        CancelStaleDrag();
        bool animated = _editor.ValidAnimationAndFrames;
        int selected = SelectedBoneIndex;
        WadMesh? skin = null;

        if (EngineSpec.OfOrUnknown(_editor.Wad.GameVersion).Wads.HasSkinnedMeshes && Configuration.AnimationEditor_ShowSkin)
            skin = WadMoveablePose.GetRenderableSkin(display);

        viewport.Begin();

        for (int i = 0; i < display.Bones.Count; i++)
        {
            // Bones without visible polygons can still own the selected gizmo.
            var transform = animated ? Model.AnimationTransforms[i] : Model.Bones[i].GlobalTransform;
            _displayedTransforms[i] = transform;
            var mesh = display.Bones[i].Mesh;

            if (mesh is null || mesh.Polys.Count == 0 || (skin is not null && mesh.Hidden))
                continue;

            var tint = i == selected ? new Vector4(1.0f, 0.0f, 0.0f, 1.0f) : Vector4.One;
            viewport.Objects.QueueMesh(mesh, transform, tint);
        }

        if (skin is not null)
            viewport.DrawSkin(commands, skin, Model, viewProjection, animated);
        else
            viewport.Objects.FlushMeshBatch(commands, viewProjection);

        // Lines do not write depth: the boxes follow the grid so that it cannot cover them.
        if (Configuration.AnimationEditor_ShowGrid)
            viewport.Lines.AddGrid(new Vector3(-GridPosition.X, GridPosition.Y, -GridPosition.Z), 8);

        if (selected >= 0)
            viewport.Lines.AddBox(Skin.Meshes[selected].BoundingBox, Model.AnimationTransforms[selected], 0xFF0000FF);

        if (animated && Configuration.AnimationEditor_ShowCollisionBox)
            viewport.Lines.AddBox(_editor.CurrentKeyFrame.BoundingBox, Matrix4x4.Identity, 0xFF00FF00);

        string message = GetText(selected);

        if (message.Length > 0)
            viewport.AddLabel(TextLabel.Screen(message, new Vector2(10.0f), Vector4.One, true, Vector2.Zero));

        var gizmo = selected >= 0 && Configuration.AnimationEditor_ShowGizmo ? _gizmo : null;
        viewport.LabelFont = RenderingDpi.GetOverlayFont(this, Configuration.Rendering3D_FontName, Configuration.Rendering3D_FontSize, Configuration.Rendering3D_FontIsBold);
        viewport.DrawOverlays(commands, viewProjection, size.Width, size.Height, gizmo);
    }

    // What a handle drags is told also without the other information, for as long as the drag lasts.
    internal string GetText(int selected)
    {
        string text = Configuration.RenderingItem_ShowDebugInfo ? GetDebugMessage(selected) : string.Empty;

        if (selected >= 0 && _editor?.ValidAnimationAndFrames == true && _gizmo?.Drag is { } drag)
        {
            string line = drag.IsMove
                ? $"Position: {_editor.CurrentKeyFrame.Translations[0]}{GizmoDragText.Moved(_gizmo)}"
                : $"Rotation in degrees: {_editor.CurrentKeyFrame.Rotations[selected] * (180.0f / MathF.PI)}{GizmoDragText.Turned(_gizmo)}";

            text = text.Length > 0 ? text + "\n" + line : line;
        }

        return text;
    }

    private string GetDebugMessage(int selected)
    {
        if (_editor?.CurrentAnim is null)
            return string.Empty;

        string message = $"Frame: {_editor.CurrentFrameIndex + 1}/{_editor.CurrentAnim.DirectXAnimation.KeyFrames.Count}";

        if (selected >= 0 && _editor.ValidAnimationAndFrames)
        {
            message += $"\nMesh: {Model.Meshes[selected].Name}\nBone: {Model.Bones[selected].Name}";
            message += $"\nRotation: {_editor.CurrentKeyFrame.Rotations[selected]}";
        }

        return message;
    }

    /// <summary>Raised when the pointer enters the viewport.</summary>
    public event EventHandler? PointerEntered;

    /// <summary>Raised while the pointer moves with the left button held (e.g. a gizmo drag).</summary>
    public event EventHandler? PointerDragged;

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        ClearGizmoHover(_gizmo);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        PointerEntered?.Invoke(this, EventArgs.Empty);
        FocusOnHover();
    }

    protected override void OnMouseWheel(PointerEventArgs e)
    {
        base.OnMouseWheel(e);

        Camera.Zoom(-e.Delta * Configuration.RenderingItem_NavigationSpeedMouseWheelZoom);
        Invalidate();
    }

    protected override void OnMouseDoubleClick(PointerEventArgs e)
    {
        base.OnMouseDoubleClick(e);

        if (e.Button == PointerButtons.Right)
            ResetCamera();
    }

    protected override void OnMouseDown(PointerEventArgs e)
    {
        base.OnMouseDown(e);

        if (_editor is null || _model is null || _gizmo is null || _display is null || _viewport is null)
            return;

        if (e.Button == PointerButtons.Left)
        {
            if (_editor.ValidAnimationAndFrames && !DisablePicking)
            {
                var ray = _viewport.GetPointerRay(Camera, ClientSize, e.X, e.Y, out _);

                if (CanPickGizmo)
                {
                    var result = PickGizmo(_gizmo, ray);
                    if (result is not null)
                    {
                        _dragFrame = _editor.CurrentKeyFrame;
                        _gizmo.ActivateGizmo(result);
                        GizmoPicked?.Invoke(this, EventArgs.Empty);
                        Invalidate();
                        return;
                    }
                }

                AnimationMesh? foundMesh = null;
                float minDistance = float.PositiveInfinity;

                for (int i = 0; i < _display.Bones.Count; i++)
                {
                    var mesh = _display.Bones[i].Mesh;

                    if (mesh is null || mesh.Polys.Count == 0 || (mesh.Hidden && _viewport.HasVisibleSkin))
                        continue;

                    var transform = GetDisplayedTransform(i);

                    if (_viewport.Objects.TryPickMesh(mesh, transform, ray, ref minDistance))
                        foundMesh = _model.Meshes[i];
                }

                int bone = _viewport.PickSkinBone(ray, ref minDistance);

                if (bone >= 0)
                    foundMesh = _model.Meshes[bone];

                if (SelectedMesh != foundMesh)
                {
                    SelectedMesh = foundMesh;
                    MeshSelected?.Invoke(this, new AnimationMeshSelectedEventArgs(Model, SelectedMesh));
                }
            }
            else
            {
                SelectedMesh = null;
                MeshSelected?.Invoke(this, new AnimationMeshSelectedEventArgs(Model, SelectedMesh));
            }
        }

        Invalidate();
    }

    protected override void OnMouseMove(PointerEventArgs e)
    {
        base.OnMouseMove(e);

        if (CancelStaleDrag())
            return;

        var isNavigating = e.Button == PointerButtons.Right || e.Button == PointerButtons.Middle;

        // Gizmo hover and dragging are irrelevant while the camera is being orbited or panned.
        if (!isNavigating && _gizmo is not null && CanPickGizmo)
        {
            var ray = _viewport.GetPointerRay(Camera, ClientSize, e.X, e.Y, out var viewProjection);

            if (_gizmo.GizmoUpdateHoverEffect(PickGizmo(_gizmo, ray)))
                Invalidate();

            if (_gizmo.MouseMoved(viewProjection, ray))
                Invalidate();
        }

        // Transform fields must read the pose produced by this mouse move.
        if (e.Button == PointerButtons.Left)
            PointerDragged?.Invoke(this, EventArgs.Empty);

        if (isNavigating)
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

    private bool CancelStaleDrag()
    {
        if (_dragFrame is null || (CanPickGizmo && ReferenceEquals(_dragFrame, _editor?.CurrentKeyFrame)))
            return false;

        ResetGizmoInteraction();
        return true;
    }

    private void ResetGizmoInteraction()
    {
        _dragFrame = null;
        CancelGizmoDrag(_gizmo);
    }

    private void EndGizmoDrag()
    {
        _dragFrame = null;

        if (_gizmo?.MouseUp() == true)
            Invalidate();
    }
}
