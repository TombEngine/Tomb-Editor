#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.Graphics;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Graphics.Text;
using TombLib.Wad;

namespace TombLib.Rendering.Preview;

/// <summary>Draws WAD mesh batches and editor overlays on a shared graphics device.</summary>
public sealed class WadViewportRenderer : IDisposable
{
    private readonly IRhiDevice _device;
    private readonly List<TextLabel> _labels = [];
    private GizmoRenderer? _gizmo;
    private GizmoRenderer? _secondaryGizmo;
    private TextRenderer? _text;
    private Matrix4x4[] _palette = [];
    private Matrix4x4[] _inverseBind = [];
    private AnimationPose? _source;
    private WadMesh? _visibleSkin;
    private readonly SkinPicker _skinPicker = new();

    /// <summary>Projection used by the most recently drawn geometry and overlays.</summary>
    public Matrix4x4? DisplayedViewProjection { get; private set; }

    public bool HasVisibleSkin => _visibleSkin is not null;

    public WadObjectPreviewRenderer Objects { get; }
    private TrianglePrimitiveRenderer? _triangles;
    public TrianglePrimitiveRenderer Triangles => _triangles ??= new(_device);
    public LinePrimitiveRenderer Lines { get; }

    public WadViewportRenderer(IRhiDevice device)
    {
        _device = device;
        Objects = new WadObjectPreviewRenderer(device) { BlendTransparentFaces = false, SingleObjectPreview = true };
        Lines = new LinePrimitiveRenderer(device);
    }

    public void Begin()
    {
        _visibleSkin = null;
        Objects.BeginMeshBatch();
        Lines.Begin();
        _triangles?.Begin();
        _labels.Clear();
    }

    /// <summary>Draws the interpolated pose or the unmodified bind mesh when the animation has no frames.</summary>
    public void DrawSkin(ICommandList commands, WadMesh skin, AnimationPose source, Matrix4x4 viewProjection, bool animated)
    {
        if (_source != source || _palette.Length != source.BindPoseTransforms.Count)
        {
            _source = source;
            _palette = new Matrix4x4[source.BindPoseTransforms.Count];
            _inverseBind = new Matrix4x4[_palette.Length];

            for (int i = 0; i < _palette.Length; i++)
            {
                if (!Matrix4x4.Invert(source.BindPoseTransforms[i], out _inverseBind[i]))
                    _inverseBind[i] = Matrix4x4.Identity;
            }
        }

        if (animated)
        {
            for (int i = 0; i < _palette.Length; i++)
                _palette[i] = _inverseBind[i] * source.AnimationTransforms[i];
        }
        else
        {
            Array.Fill(_palette, Matrix4x4.Identity);
        }

        Objects.RenderSkin(commands, skin, viewProjection, _palette);
        _visibleSkin = skin;
    }

    /// <summary>Returns the dominant bone under the pointer, or -1 if a closer object blocks the skin.</summary>
    public int PickSkinBone(Ray ray, ref float nearest)
    {
        return _visibleSkin is null ? -1 : _skinPicker.Pick(_visibleSkin, _palette, Objects, ray, ref nearest);
    }

    public OverlayFont LabelFont { get; set; }

    public void AddLabel(TextLabel label) => _labels.Add(label);

    public void DrawOverlays(ICommandList commands, Matrix4x4 viewProjection, int width, int height, BaseGizmo? gizmo, BaseGizmo? secondaryGizmo = null)
    {
        _triangles?.Flush(commands, viewProjection);
        Lines.Flush(commands, viewProjection);

        if (gizmo is not null)
        {
            _gizmo ??= new GizmoRenderer(_device);
            _gizmo.Render(commands, gizmo.GetPublicState(), viewProjection);
        }

        if (secondaryGizmo is not null)
        {
            // Each gizmo needs its own dynamic buffer until the command list is submitted.
            _secondaryGizmo ??= new GizmoRenderer(_device);
            _secondaryGizmo.Render(commands, secondaryGizmo.GetPublicState(), viewProjection);
        }

        if (_labels.Count > 0)
        {
            _text ??= new TextRenderer(_device);
            var visible = _text.PrepareVisible(_labels, viewProjection, width, height, LabelFont);
            _text.Render(commands, visible, Matrix4x4.Identity, width, height);
        }

        DisplayedViewProjection = viewProjection;
    }

    public void Dispose()
    {
        _text?.Dispose();
        _secondaryGizmo?.Dispose();
        _gizmo?.Dispose();
        _triangles?.Dispose();
        Lines.Dispose();
        Objects.Dispose();
    }
}
