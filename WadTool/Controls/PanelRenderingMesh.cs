#nullable enable

using ICommandList = TombLib.Rendering.Graphics.Rhi.ICommandList;
using RenderingPanel = TombLib.WPF.Controls.Rendering.RenderingPanel;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Numerics;
using System.Windows.Threading;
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

public class PanelRenderingMesh : RenderingPanel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public ArcBallCamera Camera { get; set; } = new ArcBallCamera(new Vector3(0.0f, 0.0f, 0.0f), 0, 0, -(float)Math.PI / 2, (float)Math.PI / 2, 512.0f, 100, 1000000, (float)Math.PI / 4.0f);

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public WadMesh Mesh
    {
        get { return _mesh; }
        set
        {
            if (_mesh == value)
                return;

            _viewport?.Objects.InvalidateAll();
            _mesh = value;
            _previewMesh = _mesh is null ? null : _mesh.Clone();
            InitializeVertexBuffer();

            if (ResetCameraOnMeshChange)
                ResetCamera();

            if (EditingMode == MeshEditingMode.VertexWeights)
                ColorizeVertexWeights();

            CurrentElement = -1;
        }
    }
    private WadMesh _mesh;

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

            if (engageUndo && !_actionStarted && value != -1)
            {
                _tool.UndoManager.PushMeshChanged(this);
                _actionStarted = true;
            }

            _tool.MeshEditorElementChanged(_currentElement);

            if (EditingMode == MeshEditingMode.VertexWeights && value != -1)
                ColorizeVertexWeights();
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

            _drawInformationForAllElements = value;
            Invalidate();
        }
    }
    private bool _drawInformationForAllElements = false;

    public bool ResetCameraOnMeshChange = true;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SafeVertexRemapLimit
    {
        // HACK: Determine remappable vertices (only for legacy engines).
        // For more info: https://www.tombraiderforums.com/showthread.php?t=132749

        get
        {
            int safeIndex = int.MaxValue;
            if (_tool.DestinationWad?.GameVersion is not (null or TRVersion.Game.TombEngine))
            {
                if (_mesh.VertexPositions.Count <= 255)
                    safeIndex = 127;
                else
                {
                    var step = (Math.Truncate((float)_mesh.VertexPositions.Count / 256.0f) - 1) * 256.0f;
                    safeIndex = _mesh.VertexPositions.Count - (int)step - 1;
                    if (safeIndex > 127) safeIndex = 127;
                }
            }
            return safeIndex;
        }
    }

    private float VertexSphereRadius
    {
        // A helper function to define vertex pick sphere radius
        get
        {
            var distances = new List<float>();

            if (Mesh is null || Mesh.VertexPositions.Count == 0)
                return 0;

            foreach (var p in Mesh.Polys)
            {
                distances.Add(Vector3.Distance(Mesh.VertexPositions[p.Index0], Mesh.VertexPositions[p.Index1]));
                distances.Add(Vector3.Distance(Mesh.VertexPositions[p.Index1], Mesh.VertexPositions[p.Index2]));

                if (p.IsTriangle)
                    distances.Add(Vector3.Distance(Mesh.VertexPositions[p.Index2], Mesh.VertexPositions[p.Index0]));
                else
                {
                    distances.Add(Vector3.Distance(Mesh.VertexPositions[p.Index2], Mesh.VertexPositions[p.Index3]));
                    distances.Add(Vector3.Distance(Mesh.VertexPositions[p.Index3], Mesh.VertexPositions[p.Index0]));
                }
            }

            return distances.Count == 0 ? 0.0f : distances.Sum() / distances.Count / 12.0f;
        }
    }

    // General state
    private WadToolClass _tool;

    // Interaction state
    private bool _actionStarted;
    private bool _highlightFace;
    private Point _lastMousePosition;
    private List<Vector3> _lastElementPos = new List<Vector3>();
    private List<int> _clickchain = new List<int>();
    private float _normalLength = 1.0f;

    // Vertex effect preview
    private readonly DispatcherTimer _previewTimer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private int _frameCount;

    // Vertex weight preview
    private const int _maxBones = 32;
    private Vector4[] _boneColors = new Vector4[_maxBones];

    // Gizmo
    private GizmoMeshEditor _gizmo;
    private WadViewportRenderer? _viewport;
    private float _vertexRadius;

    // Constants
    private readonly List<int> _oldLaraHairIndices = new List<int>() { 37, 38, 39, 40 };
    private readonly List<int> _youngLaraHairIndices = new List<int>() { 68, 69, 70, 71, 76, 77, 78, 79 };

    protected override bool Antialias => _tool.Configuration.RenderingItem_Antialias;

    protected override Vector4 ClearColor => _tool.Configuration.RenderingItem_BackgroundColor;

    public PanelRenderingMesh()
    {
        _previewTimer.Tick += new EventHandler(PreviewTimer_Tick);
        GenerateBoneColors();
    }

    public void InitializeRendering(WadToolClass tool)
    {
        if (LicenseManager.UsageMode != LicenseUsageMode.Runtime)
            return;

        _tool = tool;

        try
        {
            var device = SharedGraphicsDevice;
            var viewport = new WadViewportRenderer(device);
            viewport.Objects.BlendTransparentFaces = true;
            _viewport = viewport;
            viewport.Objects.Bilinear = Bilinear;
            _gizmo = new GizmoMeshEditor(tool.Configuration, this);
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

        if (!WireframeMode && !weights && !(faces && DrawExtraInfo))
        {
            viewport.Objects.UseVertexLuminance = _tool.DestinationWad?.GameVersion is not (null or TRVersion.Game.TombEngine);
            bool colors = EditingMode == MeshEditingMode.VertexColorsAndNormals || _previewTimer.IsEnabled;

            if (_previewTimer.IsEnabled)
                viewport.Objects.UpdateDeformation(commands, mesh);

            viewport.Objects.AlphaTest = AlphaTest;
            viewport.Objects.QueueMesh(mesh, Matrix4x4.Identity, colors ? new Vector4(Vector3.One, 0.0f) : Vector4.One);
            viewport.Objects.FlushMeshBatch(commands, viewProjection);
        }

        if (WireframeMode || weights || (faces && (DrawExtraInfo || _highlightFace)))
            DrawFaces(viewport, mesh, weights, faces);

        if (EditingMode is MeshEditingMode.VertexRemap or MeshEditingMode.VertexEffects or
            MeshEditingMode.VertexWeights or MeshEditingMode.VertexColorsAndNormals)
        {
            DrawVertices(viewport, mesh);
        }

        if (sphere)
            viewport.Lines.AddWireSphere(mesh.BoundingSphere.Center, mesh.BoundingSphere.Radius, UnitSphere.MeshBounds, 0x80FFFFFF);

        viewport.LabelFont = RenderingDpi.GetOverlayFont(this, _tool.Configuration.Rendering3D_FontName, _tool.Configuration.Rendering3D_FontSize, _tool.Configuration.Rendering3D_FontIsBold);
        viewport.DrawOverlays(commands, viewProjection, size.Width, size.Height, sphere && DrawExtraInfo ? _gizmo : null);
    }

    private void DrawFaces(WadViewportRenderer viewport, WadMesh mesh, bool weights, bool faces)
    {
        uint wire = Pack(new Vector3(1.0f - ClearColor.To3().GetLuma()));
        var positions = mesh.VertexPositions;

        for (int i = 0; i < mesh.Polys.Count; i++)
        {
            var poly = mesh.Polys[i];
            bool highlight = faces && _highlightFace && i == _currentElement && !DrawExtraInfo;

            if (!WireframeMode && !highlight && !weights && !DrawExtraInfo)
                continue;

            float strength = poly.ShineStrength == 0 ? 0.0f : (poly.ShineStrength + 32.0f) / 95.0f;
            uint face = Pack(new Vector3(1.0f, 1.0f - strength, 1.0f - strength));
            DrawTriangle(poly.Index0, poly.Index1, poly.Index2);

            if (!poly.IsTriangle)
                DrawTriangle(poly.Index2, poly.Index3, poly.Index0);

            uint ColorAt(int index)
            {
                if (!weights)
                    return face;

                return mesh.HasColors && _mesh.HasWeights ? Pack(mesh.VertexColors[index]) : 0xFF000000;
            }

            void DrawTriangle(int a, int b, int c)
            {
                if (weights || (faces && DrawExtraInfo))
                    viewport.Triangles.AddTriangle(positions[a], positions[b], positions[c], ColorAt(a), ColorAt(b), ColorAt(c));

                if (!WireframeMode && !highlight)
                    return;

                uint color = highlight ? 0xFF0000FF : wire;
                viewport.Lines.AddLine(positions[a], positions[b], color, color);
                viewport.Lines.AddLine(positions[b], positions[c], color, color);
                viewport.Lines.AddLine(positions[c], positions[a], color, color);
            }
        }
    }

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
                viewport.AddLabel(TextLabel.World(label, position, Vector4.One, _tool.Configuration.Rendering3D_DrawFontOverlays, Vector2.Zero));
        }

        foreach (var (position, index) in _remapLabels)
            viewport.AddLabel(TextLabel.World(index < 0 ? "..." : index.ToString(), position, Vector4.One, _tool.Configuration.Rendering3D_DrawFontOverlays, Vector2.Zero));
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

    private void GenerateBoneColors()
    {
        for (int i = 0; i < _maxBones; i++)
            _boneColors[i] = MathC.GetRandomColorByIndex(i, _maxBones);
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

    protected override void OnMouseEnter(EventArgs e)
    {
        // Make this control able to receive scroll and key board events...
        base.OnMouseEnter(e);
        Focus();
    }

    protected override void OnMouseWheel(PointerEventArgs e)
    {
        base.OnMouseWheel(e);

        Camera.Zoom(-e.Delta * _tool.Configuration.RenderingItem_NavigationSpeedMouseWheelZoom / 4);
        Invalidate();
    }

    protected override void OnMouseDown(PointerEventArgs e)
    {
        base.OnMouseDown(e);

        _lastMousePosition = e.Location;

        if (e.Button == PointerButtons.Left && EditingMode == MeshEditingMode.Sphere && DrawExtraInfo)
        {
            var result = _gizmo.DoPicking(Ray.GetPickRay(Camera, ClientSize, e.X, e.Y));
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
            // Warp cursor
            var delta = WarpMouseCursor(e.Location, _lastMousePosition);

            if (e.Button == PointerButtons.Right)
            {
                if ((ModifierKeys & EditorKey.Control) == EditorKey.Control)
                    Camera.Zoom(-delta.Y * _tool.Configuration.RenderingItem_NavigationSpeedMouseZoom);
                else if ((ModifierKeys & EditorKey.Shift) != EditorKey.Shift)
                    Camera.Rotate(delta.X * _tool.Configuration.RenderingItem_NavigationSpeedMouseRotate,
                                 -delta.Y * _tool.Configuration.RenderingItem_NavigationSpeedMouseRotate);
            }
            if ((e.Button == PointerButtons.Right && (ModifierKeys & EditorKey.Shift) == EditorKey.Shift) ||
                 e.Button == PointerButtons.Middle)
                Camera.MoveCameraPlane(new Vector3(delta.X, delta.Y, 0) * _tool.Configuration.RenderingItem_NavigationSpeedMouseTranslate);

            Invalidate();
        }
        else if (EditingMode != MeshEditingMode.None &&
                 EditingMode != MeshEditingMode.VertexRemap &&
                 EditingMode != MeshEditingMode.Sphere &&
                 e.Button == PointerButtons.Left)
        {
            TryPickElement(e.X, e.Y, true);
        }
        else if (EditingMode == MeshEditingMode.Sphere)
        {
            var ray = Ray.GetPickRay(Camera, ClientSize, e.X, e.Y);

            if (_gizmo.GizmoUpdateHoverEffect(_gizmo.DoPicking(ray)))
                Invalidate();
            if (_gizmo.MouseMoved(Camera.GetViewProjectionMatrix(ClientSize.Width, ClientSize.Height), ray))
            {
                Invalidate();
                if (!_actionStarted)
                {
                    _tool.UndoManager.PushMeshChanged(this);
                    _actionStarted = true;
                }
            }
        }

        _lastMousePosition = e.Location;
    }

    protected override void OnPointerCanceled()
    {
        _actionStarted = false;

        if (_gizmo?.MouseUp() == true)
            Invalidate();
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

        var ray = Ray.GetPickRay(Camera, ClientSize, x, y);

        float distance = float.MaxValue;
        int candidate = -1;

        if (EditingMode == MeshEditingMode.VertexRemap ||
            EditingMode == MeshEditingMode.VertexEffects ||
            EditingMode == MeshEditingMode.VertexWeights ||
            EditingMode == MeshEditingMode.VertexColorsAndNormals)
        {
            // Try to pick a vertex sphere

            var radius = _vertexRadius;
            for (int i = 0; i < _mesh.VertexPositions.Count; i++)
            {
                var vertex = VisibleMesh.VertexPositions[i];
                var sphere = new BoundingSphere(vertex, radius);
                float newDistance;

                if (Collision.RayIntersectsSphere(ray, sphere, out newDistance))
                {
                    if (newDistance <= distance || candidate == -1)
                    {
                        distance = newDistance;
                        candidate = i;
                    }
                }

                // Clickchain is only used for vertex picking since model may have 2 vertices at same coordinate
                // but not 2 faces with same coordinates (it means Z-fighting will appear and it is a model issue).

                if (candidate != -1)
                {
                    if (continuous && candidate != CurrentElement)
                    {
                        CurrentElement = candidate;
                        return;
                    }
                    else if (!continuous && !_clickchain.Contains(candidate))
                    {
                        CurrentElement = candidate;

                        // Reset clickchain in case other coordinate is picked
                        if (_lastElementPos.Count != 1 || _lastElementPos[0] != _mesh.VertexPositions[candidate])
                        {
                            _lastElementPos = new List<Vector3>() { _mesh.VertexPositions[candidate] };
                            _clickchain.Clear();
                        }
                        _clickchain.Add(candidate);
                        return;
                    }
                }
            }

            if (!continuous)
            {
                if (_clickchain.Count > 0)
                {
                    _clickchain.Clear();
                    TryPickElement(x, y); // All similar vertices clicked, restart picking
                }
                else
                    CurrentElement = -1;
            }
        }
        else
        {
            // Try to pick a face

            for (int i = 0; i < _mesh.Polys.Count; i++)
            {
                var poly = _mesh.Polys[i];

                for (int j = 0; j < (poly.Shape == WadPolygonShape.Quad ? 2 : 1); j++)
                {
                    var v = new Vector3[3]
                    {
                        _mesh.VertexPositions[(j == 0 ? poly.Index0 : poly.Index2)],
                        _mesh.VertexPositions[(j == 0 ? poly.Index1 : poly.Index3)],
                        _mesh.VertexPositions[(j == 0 ? poly.Index2 : poly.Index0)]
                    };

                    float newDistance;
                    if (Collision.RayIntersectsTriangle(ray, v[0], v[1], v[2], poly.Texture.DoubleSided, out newDistance))
                    {
                        if (newDistance <= distance || candidate == -1)
                        {
                            distance = newDistance;
                            candidate = i;
                        }
                    }
                }
            }

            if (candidate != -1)
            {
                if (continuous && candidate != CurrentElement)
                {
                    CurrentElement = candidate;
                }
                else
                {
                    CurrentElement = candidate;
                    _clickchain.Clear(); // Clickchain is not used for face picking, so clear it just in case.
                }
            }
        }
    }

    public void InitializeVertexBuffer()
    {
        _vertexRadius = VertexSphereRadius * 0.5f;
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
            var bs = Mesh.CalculateBoundingSphere();
            center = bs.Center;
            radius = bs.Radius * 1.15f; // Zoom out a bit
        }

        Camera = new ArcBallCamera(center, 0, 0, -(float)Math.PI / 2, (float)Math.PI / 2, radius * 3, 50, 1000000, (float)Math.PI / 4.0f);
        Invalidate();
    }

    private void TransformVertices()
    {
        if (_mesh is null || _previewMesh is null || _mesh.VertexPositions.Count == 0 || !_mesh.HasAttributes)
            return;

        for (int i = 0; i < _mesh.VertexPositions.Count; i++)
        {
            var v = _mesh.VertexPositions[i];
            var a = _mesh.VertexAttributes[i];

            var hash = MathC.GetVector3Hash(v).GetHashCode();

            var wibble = (float)Math.Sin((((_frameCount + hash) % 64) / 64.0f) * (Math.PI * 2));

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

        if (_previewMesh is null)
            _previewMesh = _mesh.Clone();

        for (int i = 0; i < _mesh.VertexPositions.Count; i++)
        {
            var color = Vector4.UnitW;

            for (int w = 0; w < 4; w++)
            {
                int boneIndex = _mesh.VertexWeights[i].Index[w];
                float weight = _mesh.VertexWeights[i].Weight[w];

                if (boneIndex >= 0 && boneIndex < _maxBones && weight > 0)
                {
                    var boneColor = _boneColors[boneIndex];
                    color += boneColor * weight;
                }
            }

            if (!_previewMesh.HasColors)
                _previewMesh.VertexColors.Add(color.To3());
            else
                _previewMesh.VertexColors[i] = color.To3();
        }
    }

    private void PreviewTimer_Tick(object? sender, EventArgs e)
    {
        TransformVertices();
        Invalidate();
        _frameCount++;
    }

    public void InvalidateMesh()
    {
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

        _previewMesh = null;
        Invalidate();
    }
}
