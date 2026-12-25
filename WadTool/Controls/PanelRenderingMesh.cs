#nullable enable

using ICommandList = TombLib.Rendering.Graphics.Rhi.ICommandList;
using RenderingPanel = TombLib.WPF.Controls.Rendering.RenderingPanel;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Numerics;
using System.Windows.Threading;
using TombLib;
using TombLib.Graphics;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Text;
using TombLib.Rendering.Preview;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF.Controls.Rendering;

namespace WadTool.Controls;

public class PanelRenderingMesh : RenderingPanel
{
    /// <summary>Raised after the picked element (a face or a vertex, by the editing mode) was set, with its index, or <c>-1</c> for none.</summary>
    public event EventHandler<int>? ElementChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ArcBallCamera Camera { get; set; } = new ArcBallCamera(new Vector3(0.0f, 0.0f, 0.0f), 0, 0, -(float)Math.PI / 2, (float)Math.PI / 2, 512.0f, 100, 1000000, (float)Math.PI / 4.0f);

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public WadMesh Mesh
    {
        get { return _mesh; }
        set
        {
            if (_mesh != value)
                Load(value, resetCamera: true);
        }
    }
    private WadMesh _mesh;
    private BoundingSphere? _geometryBounds;

    // Camera framing and gizmo size follow the vertices, independently of the editable collision sphere.
    internal BoundingSphere GeometryBounds => _geometryBounds ??= Mesh.CalculateBoundingSphere();

    public WadMesh VisibleMesh => ((_editingMode == MeshEditingMode.VertexWeights || _previewTimer.IsEnabled) && _previewMesh is not null) ? _previewMesh : _mesh;
    private WadMesh? _previewMesh;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public MeshEditingMode EditingMode
    {
        get {  return _editingMode; }
        set
        {
            if (_editingMode == value)
                return;

            if (value != MeshEditingMode.VertexEffects)
                StopPreview();

            if (value == MeshEditingMode.VertexWeights)
                ColorizeVertexWeights();

            CurrentElement = -1;
            ResetMeshInteraction();
            _editingMode = value;
            Invalidate();
        }
    }
    private MeshEditingMode _editingMode = MeshEditingMode.None;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CurrentElement
    {
        get { return _currentElement; }
        set
        {
            if (Mesh is null)
                return;

            bool engageUndo = false;

            switch (EditingMode)
            {
                case MeshEditingMode.FaceAttributes:
                    if (_currentElement == value) return;  // Face mode does not need continuous editing of same element
                    SelectElement(value);
                    engageUndo = !ModifierKeys.HasFlag(EditorKey.Alt);
                    break;

                case MeshEditingMode.VertexEffects:
                case MeshEditingMode.VertexColorsAndNormals:
                case MeshEditingMode.VertexWeights:
                case MeshEditingMode.VertexRemap:
                    SelectElement(value);
                    engageUndo = !ModifierKeys.HasFlag(EditorKey.Alt) && EditingMode != MeshEditingMode.VertexRemap;
                    break;

                default:
                    _currentElement = -1;
                    break;
            }

            if (engageUndo && value != -1)
                BeginMeshChange();

            ElementChanged?.Invoke(this, _currentElement);
        }
    }
    private int _currentElement = -1;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool WireframeMode
    {
        get { return _wireframeMode; }
        set
        {
            if (_wireframeMode == value)
                return;

            _wireframeMode = value;
            Invalidate();
        }
    }
    private bool _wireframeMode = false;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool AlphaTest
    {
        get { return _alphaTest; }
        set
        {
            if (_alphaTest == value)
                return;

            _alphaTest = value;
            Invalidate();
        }
    }
    private bool _alphaTest = false;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Bilinear
    {
        get { return _bilinear; }
        set
        {
            if (_bilinear == value)
                return;

            if (_viewport is not null)
                _viewport.Objects.Bilinear = value;

            _bilinear = value;
            Invalidate();
        }
    }
    private bool _bilinear = false;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool DrawGrid
    {
        get { return _drawGrid; }
        set
        {
            if (_drawGrid == value)
                return;

            _drawGrid = value;
            Invalidate();
        }
    }
    private bool _drawGrid = false;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool DrawExtraInfo
    {
        get { return _drawInformationForAllElements; }
        set
        {
            if (_drawInformationForAllElements == value)
                return;

            if (!value && EditingMode == MeshEditingMode.Sphere)
                ResetMeshInteraction();

            _drawInformationForAllElements = value;
            Invalidate();
        }
    }
    private bool _drawInformationForAllElements = false;

    /// <summary>
    /// Gets the highest vertex index that a skin joint connects to in the game: the limit of the legacy engines, or
    /// <see cref="int.MaxValue"/> for TombEngine.
    /// </summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SafeVertexRemapLimit
    {
        get
        {
            if (_gameVersion is not { } version || !EngineSpec.OfOrUnknown(version).Wads.HasSkinJointVertexLimit)
                return int.MaxValue;

            return SkinJointVertexLimit.GetHighestSafeIndex(_mesh.VertexPositions.Count);
        }
    }

    // Scale marker diameter with the average edge length, excluding quad diagonals.
    private float GetVertexDiameter()
    {
        if (_mesh is null || _mesh.VertexPositions.Count == 0)
            return 0.0f;

        var positions = _mesh.VertexPositions;
        double total = 0.0;
        int count = 0;

        foreach (var face in _mesh.Polys)
        {
            if (!face.HasValidIndices(positions.Count))
                continue;

            total += Vector3.Distance(positions[face.Index0], positions[face.Index1]);
            total += Vector3.Distance(positions[face.Index1], positions[face.Index2]);

            if (face.IsTriangle)
            {
                total += Vector3.Distance(positions[face.Index2], positions[face.Index0]);
                count += 3;
            }
            else
            {
                total += Vector3.Distance(positions[face.Index2], positions[face.Index3]);
                total += Vector3.Distance(positions[face.Index3], positions[face.Index0]);
                count += 4;
            }
        }

        return count == 0 ? 0.0f : (float)total / count / 12.0f;
    }

    // General state: the undo stack of the editor and the game version of its wad
    private Action? _recordStep;
    private TRVersion.Game? _gameVersion;
    private Configuration _configuration = new();

    // Interaction state
    private bool _actionStarted;
    private bool _highlightFace;
    private int _lastPickedVertex = -1;
    private float _normalLength = 1.0f;
    private readonly WadMeshPicker _facePicker = new();

    // Vertex effect preview
    private readonly DispatcherTimer _previewTimer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private int _frameCount;
    private int[]? _effectPhases;

    // Vertex labels sit two pixels right of and below the vertex, as in the classic renderer.
    private static readonly Vector2 s_labelOffset = new(2.0f, 2.0f);

    private const int EffectPeriod = 64;
    private static readonly float[] s_effectWave = CreateEffectWave();

    // Vertex weight preview
    private static readonly Vector4[] s_boneColors = GenerateBoneColors();

    // Gizmo
    private GizmoMeshEditor _gizmo;
    private Vector3? _displayedGizmoCenter;
    private WadViewportRenderer? _viewport;
    private bool _vertexColorsDirty;
    private float _vertexRadius;

    // Constants
    private readonly List<int> _oldLaraHairIndices = new List<int>() { 37, 38, 39, 40 };
    private readonly List<int> _youngLaraHairIndices = new List<int>() { 68, 69, 70, 71, 76, 77, 78, 79 };

    protected override bool Antialias => _configuration.RenderingItem_Antialias;

    protected override Vector4 ClearColor => _configuration.RenderingItem_BackgroundColor;

    public PanelRenderingMesh()
    {
        _previewTimer.Tick += new EventHandler(PreviewTimer_Tick);
    }

    /// <summary>Shows a mesh that an undo step put back, whether or not the panel showed it before. The camera stays.</summary>
    /// <param name="mesh">The mesh.</param>
    public void ShowRestored(WadMesh mesh)
        => Load(mesh, resetCamera: false);

    private void Load(WadMesh mesh, bool resetCamera)
    {
        ResetMeshInteraction();
        _viewport?.Objects.InvalidateAll();
        _displayedGizmoCenter = null;
        _mesh = mesh;
        _previewMesh = _previewTimer.IsEnabled ? _mesh?.Clone() : null;
        InitializeVertexBuffer();

        if (resetCamera)
            ResetCamera();

        if (EditingMode == MeshEditingMode.VertexWeights)
            ColorizeVertexWeights();

        CurrentElement = -1;
    }

    /// <summary>Starts the rendering.</summary>
    /// <param name="recordStep">Records the mesh as an undo step, before a click or a drag in the panel changes it.</param>
    /// <param name="configuration">The configuration.</param>
    /// <param name="gameVersion">The game of the wad.</param>
    public void InitializeRendering(Action recordStep, Configuration configuration, TRVersion.Game gameVersion)
    {
        _recordStep = recordStep;

        if (LicenseManager.UsageMode != LicenseUsageMode.Runtime)
            return;

        _gameVersion = gameVersion;
        _configuration = configuration;

        try
        {
            var device = SharedGraphicsDevice;
            var viewport = new WadViewportRenderer(device);
            viewport.Objects.BlendTransparentFaces = true;
            _viewport = viewport;
            viewport.Objects.Bilinear = Bilinear;
            _gizmo = new GizmoMeshEditor(configuration, this);
            InitializeSurface(device, commands => DrawMesh(commands, viewport));
        }
        catch
        {
            _viewport?.Dispose();
            _viewport = null;
            throw;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _viewport?.Dispose();
            _previewTimer.Stop();
            _previewTimer.Tick -= PreviewTimer_Tick;
        }

        base.Dispose(disposing);
    }

    private void DrawMesh(ICommandList commands, WadViewportRenderer viewport)
    {
        if (VisibleMesh is not { } mesh)
            return;

        var size = ClientSize;
        var viewProjection = Camera.GetViewProjectionMatrix(size.Width, size.Height);
        viewport.Begin();

        if (DrawGrid)
            viewport.Lines.AddGrid(Vector3.Zero, 8);

        bool weights = EditingMode == MeshEditingMode.VertexWeights;
        bool faces = EditingMode == MeshEditingMode.FaceAttributes;
        bool sphere = EditingMode == MeshEditingMode.Sphere;

        // The classic wireframe draws the edges of the textured mesh, darkened against the background.
        bool wireframeMesh = WireframeMode && viewport.Objects.Device.Capabilities.SupportsWireframe;

        if (wireframeMesh || (!WireframeMode && !weights && !(faces && DrawExtraInfo)))
        {
            viewport.Objects.UseVertexLuminance = _gameVersion is { } version && !EngineSpec.OfOrUnknown(version).Wads.HasVertexColors;
            bool colors = EditingMode == MeshEditingMode.VertexColorsAndNormals || _previewTimer.IsEnabled;

            if (_previewTimer.IsEnabled)
            {
                viewport.Objects.UpdateDeformation(commands, mesh);
            }
            else if (_vertexColorsDirty)
            {
                viewport.Objects.UpdateDeformation(commands, mesh, colorsOnly: true);
                _vertexColorsDirty = false;
            }

            var tint = wireframeMesh ? new Vector4(new Vector3(GetWireframeShade()), 1.0f) : colors ? new Vector4(Vector3.One, 0.0f) : Vector4.One;
            viewport.Objects.AlphaTest = AlphaTest && !wireframeMesh;
            viewport.Objects.Wireframe = wireframeMesh;
            viewport.Objects.QueueMesh(mesh, Matrix4x4.Identity, tint);
            viewport.Objects.FlushMeshBatch(commands, viewProjection);
            viewport.Objects.Wireframe = false;
        }

        if (WireframeMode || weights || (faces && (DrawExtraInfo || _highlightFace)))
            DrawFaces(viewport, mesh, weights, faces, WireframeMode && !wireframeMesh);

        if (EditingMode is MeshEditingMode.VertexRemap or MeshEditingMode.VertexEffects or
            MeshEditingMode.VertexWeights or MeshEditingMode.VertexColorsAndNormals)
        {
            DrawVertices(viewport, mesh);
        }

        if (sphere)
            viewport.Lines.AddWireSphere(mesh.BoundingSphere.Center, mesh.BoundingSphere.Radius, UnitSphere.MeshBounds, 0xBFFFFFFF);

        viewport.LabelFont = RenderingDpi.GetOverlayFont(this, _configuration.Rendering3D_FontName, _configuration.Rendering3D_FontSize, _configuration.Rendering3D_FontIsBold);
        var gizmo = sphere && DrawExtraInfo ? _gizmo : null;

        if (gizmo?.Drag is { } drag)
        {
            string text = drag.IsMove ? $"Center: {mesh.BoundingSphere.Center}{GizmoDragText.Moved(gizmo)}" : $"Radius: {mesh.BoundingSphere.Radius:0.##}{GizmoDragText.Scaled(gizmo)}";
            viewport.AddLabel(TextLabel.Screen(text, new Vector2(10.0f), Vector4.One, true, Vector2.Zero));
        }

        viewport.DrawOverlays(commands, viewProjection, size.Width, size.Height, gizmo);
        _displayedGizmoCenter = gizmo is null ? null : mesh.BoundingSphere.Center;
    }

    private void DrawFaces(WadViewportRenderer viewport, WadMesh mesh, bool weights, bool faces, bool wireLines)
    {
        bool showShine = faces && DrawExtraInfo;
        bool highlightOnly = !WireframeMode && !weights && !showShine;
        int highlighted = faces && _highlightFace && !showShine ? _currentElement : -1;

        if (highlightOnly && (uint)highlighted >= mesh.Polys.Count)
            return;

        int start = highlightOnly ? highlighted : 0;
        int end = highlightOnly ? highlighted + 1 : mesh.Polys.Count;
        uint wire = wireLines ? Pack(new Vector3(GetWireframeShade())) : 0;
        var positions = mesh.VertexPositions;

        for (int i = start; i < end; i++)
        {
            var poly = mesh.Polys[i];
            if (!poly.HasValidIndices(positions.Count))
                continue;

            bool highlight = i == highlighted;
            uint face = 0;

            if (showShine)
            {
                float strength = poly.ShineStrength == 0 ? 0.0f : (poly.ShineStrength + 32.0f) / 95.0f;
                face = Pack(new Vector3(1.0f, 1.0f - strength, 1.0f - strength));
            }

            DrawTriangle(poly.Index0, poly.Index1, poly.IsTriangle ? poly.Index2 : poly.Index3);

            if (!poly.IsTriangle)
                DrawTriangle(poly.Index3, poly.Index1, poly.Index2);

            uint ColorAt(int index)
            {
                if (!weights)
                    return face;

                return mesh.HasColors && _mesh.HasWeights ? Pack(mesh.VertexColors[index]) : 0xFF000000;
            }

            void DrawTriangle(int a, int b, int c)
            {
                if (weights || showShine)
                    viewport.Triangles.AddTriangle(positions[a], positions[b], positions[c], ColorAt(a), ColorAt(b), ColorAt(c));

                if (!wireLines && !highlight)
                    return;

                uint color = highlight ? 0xFF0000FF : wire;
                viewport.Lines.AddLine(positions[a], positions[b], color, color);
                viewport.Lines.AddLine(positions[b], positions[c], color, color);
                viewport.Lines.AddLine(positions[c], positions[a], color, color);
            }
        }
    }

    private float GetWireframeShade()
        => 1.0f - ClearColor.To3().GetLuma();

    private static uint Pack(Vector3 color)
    {
        var rgb = Vector3.Clamp(color, Vector3.Zero, Vector3.One) * 255.0f;
        return 0xFF000000 | (uint)rgb.X | ((uint)rgb.Y << 8) | ((uint)rgb.Z << 16);
    }

    private readonly Dictionary<Vector3, int> _remapLabels = [];

    private void DrawVertices(WadViewportRenderer viewport, WadMesh mesh)
    {
        int safe = EditingMode == MeshEditingMode.VertexRemap ? SafeVertexRemapLimit : -1;
        _remapLabels.Clear();

        for (int i = 0; i < mesh.VertexPositions.Count; i++)
        {
            var position = mesh.VertexPositions[i];
            bool selected = i == _currentElement;

            if (!selected && (uint)_currentElement < _mesh.VertexPositions.Count && _mesh.VertexPositions[i] == _mesh.VertexPositions[_currentElement])
                continue;

            uint color = selected ? 0x800000FF : VertexColor(i, safe);
            viewport.Triangles.AddMarker(position, _vertexRadius, color);

            if (!DrawExtraInfo && !selected)
                continue;

            string label = string.Empty;

            switch (EditingMode)
            {
                case MeshEditingMode.VertexRemap:
                    if (!_remapLabels.TryAdd(position, i))
                        _remapLabels[position] = -1;
                    break;

                case MeshEditingMode.VertexWeights when _mesh.HasWeights:
                    label = _mesh.VertexWeights[i].ToString();
                    break;

                case MeshEditingMode.VertexEffects when _mesh.HasAttributes:
                    label = _mesh.VertexAttributes[i].Glow + ", " + _mesh.VertexAttributes[i].Move;
                    break;

                case MeshEditingMode.VertexColorsAndNormals when _mesh.HasNormals:
                    var normal = _mesh.VertexNormals[i];
                    uint line = selected ? 0xFF0000FF : uint.MaxValue;

                    if (normal.LengthSquared() > 0.0f)
                        viewport.Lines.AddLine(position, position + Vector3.Normalize(normal) * _normalLength, line, line);
                    break;
            }

            if (!string.IsNullOrEmpty(label))
                viewport.AddLabel(TextLabel.World(label, position, Vector4.One, _configuration.Rendering3D_DrawFontOverlays, Vector2.Zero, s_labelOffset));
        }

        foreach (var (position, index) in _remapLabels)
            viewport.AddLabel(TextLabel.World(index < 0 ? "..." : index.ToString(), position, Vector4.One, _configuration.Rendering3D_DrawFontOverlays, Vector2.Zero, s_labelOffset));
    }

    private uint VertexColor(int index, int safe)
    {
        if (EditingMode == MeshEditingMode.VertexRemap)
            return index <= safe ? 0xCCFF4D00 : 0xCC00CCCC;

        if (EditingMode == MeshEditingMode.VertexWeights)
            return _mesh.HasWeights ? uint.MaxValue : 0xFF000000;

        if (EditingMode != MeshEditingMode.VertexEffects)
            return 0x99FFFFFF;

        if (!_mesh.HasAttributes)
            return 0xCC000000;

        var attribute = _mesh.VertexAttributes[index];
        float glow = attribute.Glow == 0 ? 0.0f : (attribute.Glow + 64.0f) / 128.0f;
        float move = attribute.Move == 0 ? 0.0f : (attribute.Move + 64.0f) / 128.0f;
        return (Pack(new Vector3(0.0f, glow, move)) & 0xFFFFFF) | 0xB3000000;
    }

    private static Vector4[] GenerateBoneColors()
    {
        // Interleave new hues between the original 32 colors to preserve existing bone colors.
        const int originalCount = 32;
        var colors = new Vector4[WadMoveablePose.MaxBones];

        for (int i = 0; i < colors.Length; i++)
        {
            int index = i % originalCount * (colors.Length / originalCount) + i / originalCount;
            colors[i] = MathC.GetRandomColorByIndex(index, colors.Length);
        }

        return colors;
    }

    public void SelectElement(int element, bool highlight = false)
    {
        if (EditingMode == MeshEditingMode.FaceAttributes)
            _currentElement = (Mesh.Polys.Count > element) ? element : -1;
        else if (EditingMode != MeshEditingMode.Sphere)
            _currentElement = (Mesh.VertexPositions.Count > element) ? element : -1;

        _highlightFace = highlight;

        if (EditingMode != MeshEditingMode.None)
            Invalidate();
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

        Camera.Zoom(-e.Delta * _configuration.RenderingItem_NavigationSpeedMouseWheelZoom / 4);
        Invalidate();
    }

    protected override void OnMouseDown(PointerEventArgs e)
    {
        base.OnMouseDown(e);

        if (e.Button == PointerButtons.Left && EditingMode == MeshEditingMode.Sphere && DrawExtraInfo)
        {
            var result = PickSphereGizmo(_viewport.GetPointerRay(Camera, ClientSize, e.X, e.Y, out _));
            if (result is not null)
            {
                _gizmo.ActivateGizmo(result);
                Invalidate();
                return;
            }
        }
    }

    protected override void OnMouseMove(PointerEventArgs e)
    {
        base.OnMouseMove(e);

        if (e.Button == PointerButtons.Right || e.Button == PointerButtons.Middle)
        {
            var delta = NavigationDelta(e.Location, wrap: true);
            var config = _configuration;
            ViewportMotion.Navigate(Camera, delta, e.Button, ModifierKeys, config.RenderingItem_NavigationSpeedMouseRotate,
                config.RenderingItem_NavigationSpeedMouseZoom, config.RenderingItem_NavigationSpeedMouseTranslate);

            Invalidate();
        }
        else if (EditingMode != MeshEditingMode.None &&
                 EditingMode != MeshEditingMode.VertexRemap &&
                 EditingMode != MeshEditingMode.Sphere &&
                 e.Button == PointerButtons.Left)
        {
            TryPickElement(e.X, e.Y, true);
        }
        else if (EditingMode == MeshEditingMode.Sphere && DrawExtraInfo)
        {
            var ray = _viewport.GetPointerRay(Camera, ClientSize, e.X, e.Y, out var viewProjection);

            if (_gizmo.GizmoUpdateHoverEffect(PickSphereGizmo(ray)))
                Invalidate();

            if (_gizmo.MouseMoved(viewProjection, ray))
                Invalidate();
        }
    }

    protected override void OnPointerCanceled()
    {
        ResetMeshInteraction();
        Invalidate();
    }

    private PickingResultGizmo? PickSphereGizmo(Ray ray)
    {
        if (_displayedGizmoCenter is not { } center)
            return null;

        return _gizmo.PickAtDisplayedPosition(ray, Mesh.BoundingSphere.Center, center);
    }

    internal void UpdateBoundingSphere(BoundingSphere sphere)
    {
        if (Mesh.BoundingSphere.Equals(sphere))
            return;

        BeginMeshChange();
        Mesh.BoundingSphere = sphere;
        CurrentElement = -1;
    }

    private void BeginMeshChange()
    {
        if (_actionStarted)
            return;

        _recordStep?.Invoke();
        _actionStarted = true;
    }

    private void ResetMeshInteraction()
    {
        _actionStarted = false;
        _lastPickedVertex = -1;
        CancelGizmoDrag(_gizmo);
    }

    protected override void OnMouseUp(PointerEventArgs e)
    {
        base.OnMouseUp(e);

        if (e.Button != PointerButtons.Left)
            return;

        CurrentElement = -1;

        if (EditingMode == MeshEditingMode.Sphere && _gizmo.MouseUp())
            Invalidate();

        if (EditingMode != MeshEditingMode.None)
            TryPickElement(e.X, e.Y);

        _actionStarted = false;
    }

    protected override void OnMouseDoubleClick(PointerEventArgs e)
    {
        base.OnMouseDoubleClick(e);

        if (e.Button == PointerButtons.Right)
            ResetCamera();
    }

    private void TryPickElement(float x, float y, bool continuous = false)
    {
        if (_mesh is null)
            return;

        var ray = _viewport.GetPointerRay(Camera, ClientSize, x, y, out _);

        int candidate;

        if (EditingMode == MeshEditingMode.FaceAttributes)
        {
            var visible = VisibleMesh;
            candidate = ReferenceEquals(visible, _mesh)
                ? _facePicker.PickCachedFace(visible, ray)
                : WadMeshPicker.PickFace(visible, ray);
        }
        else if (EditingMode is MeshEditingMode.VertexRemap or MeshEditingMode.VertexEffects or
            MeshEditingMode.VertexWeights or MeshEditingMode.VertexColorsAndNormals)
        {
            candidate = WadMeshPicker.PickVertex(VisibleMesh, ray, _vertexRadius, continuous ? -1 : _lastPickedVertex);
            _lastPickedVertex = continuous ? -1 : candidate;
        }
        else
        {
            return;
        }

        if (candidate >= 0 && (!continuous || candidate != CurrentElement))
            CurrentElement = candidate;
    }

    public void InitializeVertexBuffer()
    {
        _vertexRadius = GetVertexDiameter() * 0.5f;
        _normalLength = _vertexRadius * 6.0f;
        InvalidateMesh();
    }

    public void ResetCamera()
    {
        // Smart reset camera which fits an object into window. Later reuse for TE item preview!

        var center = Vector3.Zero;
        var radius = 256.0f;

        if (Mesh is not null)
        {
            var bs = GeometryBounds;
            center = bs.Center;
            radius = bs.Radius * 1.15f; // Zoom out a bit
        }

        Camera = new ArcBallCamera(center, 0, 0, -(float)Math.PI / 2, (float)Math.PI / 2, radius * 3, 50, 1000000, (float)Math.PI / 4.0f);
        Invalidate();
    }

    private static float[] CreateEffectWave()
    {
        // Preserve the signed remainder used by the original animation for negative position hashes.
        var wave = new float[EffectPeriod * 2 - 1];

        for (int phase = 1 - EffectPeriod; phase < EffectPeriod; phase++)
            wave[phase + EffectPeriod - 1] = (float)Math.Sin((phase / (float)EffectPeriod) * Math.Tau);

        return wave;
    }

    private void TransformVertices()
    {
        if (_mesh is null || _previewMesh is null || _mesh.VertexPositions.Count == 0 || !_mesh.HasAttributes)
            return;

        // Effect phases depend only on the undeformed geometry.
        if (_effectPhases is null || _effectPhases.Length != _mesh.VertexPositions.Count)
        {
            _effectPhases = new int[_mesh.VertexPositions.Count];

            for (int i = 0; i < _effectPhases.Length; i++)
                _effectPhases[i] = MathC.GetVector3Hash(_mesh.VertexPositions[i]).GetHashCode();
        }

        for (int i = 0; i < _mesh.VertexPositions.Count; i++)
        {
            var v = _mesh.VertexPositions[i];
            var a = _mesh.VertexAttributes[i];

            int phase = (_frameCount + _effectPhases[i]) % EffectPeriod;
            float wibble = s_effectWave[phase + EffectPeriod - 1];

            var newPos = v;
            var newCol = _mesh.HasColors ? _mesh.VertexColors[i] : Vector3.One;

            if (a.Glow > 0.0f)
            {
                float intensity = a.Glow / 63.0f * (float)MathC.Lerp(-0.5f, 1.0f, wibble * 0.5f + 0.5f);
                newCol = Vector3.Min(newCol + new Vector3(intensity, intensity, intensity), new Vector3(2));
            }

            if (a.Move > 0.0f)
                newPos.Y += wibble * a.Move / 63.0f * 128.0f; // 128 units offset to top and bottom (256 total)

            _previewMesh.VertexPositions[i] = newPos;

            if (!_previewMesh.HasColors)
                _previewMesh.VertexColors.Add(newCol);
            else
                _previewMesh.VertexColors[i] = newCol;
        }
    }

    public void ColorizeVertexWeights()
    {
        if (_mesh is null || _mesh.VertexPositions.Count == 0 || !_mesh.HasWeights)
            return;

        _previewMesh ??= _mesh.Clone();
        var colors = _previewMesh.VertexColors;
        colors.Clear();
        colors.EnsureCapacity(_mesh.VertexPositions.Count);

        for (int i = 0; i < _mesh.VertexPositions.Count; i++)
            colors.Add(GetWeightColor(i));
    }

    internal void UpdateVertexWeightColor(int index)
    {
        if (_previewMesh is null || !_previewMesh.HasColors)
        {
            ColorizeVertexWeights();
            return;
        }

        _previewMesh.VertexColors[index] = GetWeightColor(index);
    }

    private Vector3 GetWeightColor(int index)
    {
        var weights = _mesh.VertexWeights[index];
        var color = Vector4.Zero;

        for (int i = 0; i < 4; i++)
        {
            int bone = weights.Index[i];
            float weight = weights.Weight[i];

            if (bone >= 0 && bone < s_boneColors.Length && weight > 0.0f)
                color += s_boneColors[bone] * weight;
        }

        return color.To3();
    }

    private void PreviewTimer_Tick(object? sender, EventArgs e)
    {
        if (!IsVisible || !AllowRendering)
            return;

        TransformVertices();
        Invalidate();
        _frameCount++;
    }

    internal void InvalidateVertexColors()
    {
        _vertexColorsDirty = true;
        Invalidate();
    }

    public void InvalidateMesh()
    {
        _effectPhases = null;
        _facePicker.Clear();
        _geometryBounds = null;
        InvalidateFaceAttributes();
    }

    internal void InvalidateFaceAttributes()
    {
        _vertexColorsDirty = false;

        if (_mesh is not null)
            _viewport?.Objects.InvalidateMesh(_mesh);

        if (_previewMesh is not null)
            _viewport?.Objects.InvalidateMesh(_previewMesh);

        Invalidate();
    }

    public void StartPreview()
    {
        _frameCount = 0;
        _previewMesh = _mesh.Clone();
        _previewTimer.Start();
    }

    public void StopPreview()
    {
        _previewTimer.Stop();
        if (_previewMesh is not null)
            _viewport?.Objects.InvalidateMesh(_previewMesh);

        _effectPhases = null;
        _previewMesh = null;
        Invalidate();
    }
}
