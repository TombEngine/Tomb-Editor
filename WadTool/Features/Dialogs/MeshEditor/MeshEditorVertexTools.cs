#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TombLib.Input;
using TombLib.Rendering.Preview;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.MeshEditing;
using TombLib.WPF;
using TombLib.WPF.Input;
using TombLib.WPF.Services.Abstract;
using WadTool.Controls;
using Drawing = System.Drawing;
using Media = System.Windows.Media;

namespace WadTool.Features.Dialogs.MeshEditor;

/// <summary>
/// The vertex modes of the mesh editor: the vertex remap with its automatic fit, the normals and shades, the vertex effects and the vertex weights. A click on a vertex paints
/// the values of the mode on it, or reads them from it with Alt; the buttons apply them to every vertex.
/// </summary>
public sealed partial class MeshEditorVertexTools : ObservableObject
{
    /// <summary>The highest bone index that a vertex weight can name.</summary>
    public const double MaximumBoneIndex = WadMoveablePose.MaxBones - 1;

    private readonly MeshEditorContext _context;
    private readonly IColorPickerService _colorPickerService;

    private Drawing.Color _vertexColor = Drawing.Color.White;

    // Vertex remap
    [ObservableProperty] private double _vertexNum;
    [ObservableProperty] private bool _remapEnabled;

    // Vertex effects
    [ObservableProperty] private double _glow;
    [ObservableProperty] private double _move;

    // Vertex weights (4 slots)
    [ObservableProperty] private double _weightIndex1, _weightIndex2, _weightIndex3, _weightIndex4;
    [ObservableProperty] private double _weightValue1, _weightValue2, _weightValue3, _weightValue4;

    // Vertex color
    [ObservableProperty] private Media.Brush _vertexColorBrush = Media.Brushes.White;

    /// <summary>Initializes the vertex modes of an editor.</summary>
    /// <param name="context">What the parts of the editor share.</param>
    /// <param name="colorPickerService">The color picker of the shade color.</param>
    internal MeshEditorVertexTools(MeshEditorContext context, IColorPickerService colorPickerService)
    {
        _context = context;
        _colorPickerService = colorPickerService;
    }

    private static EditorKey ModifierKeys => KeyboardState.ModifierKeys;

    private MeshVertexWeight Weight
        => new((int)WeightIndex1, (float)WeightValue1, (int)WeightIndex2, (float)WeightValue2, (int)WeightIndex3, (float)WeightValue3, (int)WeightIndex4, (float)WeightValue4);

    /// <summary>Enables the remap for a picked vertex in the remap mode and puts its number into the field.</summary>
    /// <param name="panel">The viewport of the mesh.</param>
    public void UpdateRemap(PanelRenderingMesh panel)
    {
        RemapEnabled = panel.EditingMode == MeshEditingMode.VertexRemap && panel.CurrentElement != -1;

        if (RemapEnabled)
            VertexNum = panel.CurrentElement;
    }

    /// <summary>Paints the effects on a clicked vertex, or reads them from it with Alt.</summary>
    /// <param name="panel">The viewport of the mesh.</param>
    /// <param name="index">The index of the vertex.</param>
    public void EditEffects(PanelRenderingMesh panel, int index)
    {
        if (!panel.Mesh.HasAttributes)
            GenerateMissingVertexData(panel.Mesh);

        if (ModifierKeys == EditorKey.Alt)
        {
            Glow = panel.Mesh.VertexAttributes[index].Glow;
            Move = panel.Mesh.VertexAttributes[index].Move;
            return;
        }

        panel.Mesh.VertexAttributes[index] = new VertexAttributes { Glow = (int)Glow, Move = (int)Move };
        _context.Changes.MarkEdited();
        panel.InvalidateMesh();
    }

    /// <summary>Paints the weight on a clicked vertex, or reads it from it with Alt, and colors the vertices by their bones.</summary>
    /// <param name="panel">The viewport of the mesh.</param>
    /// <param name="index">The index of the vertex.</param>
    public void EditWeight(PanelRenderingMesh panel, int index)
    {
        bool hadWeights = panel.Mesh.HasWeights;
        bool sampling = ModifierKeys == EditorKey.Alt;

        if (!hadWeights)
            GenerateMissingVertexData(panel.Mesh);

        if (sampling)
        {
            ReadWeight(panel, index);
        }
        else
        {
            MeshVertexEdits.SetWeight(panel.Mesh, index, Weight);
            _context.Changes.MarkEdited();
        }

        if (!hadWeights)
            panel.ColorizeVertexWeights();
        else if (!sampling)
            panel.UpdateVertexWeightColor(index);

        panel.Invalidate();
    }

    /// <summary>Paints the shade on a clicked vertex, or picks the shade from it with Alt.</summary>
    /// <param name="panel">The viewport of the mesh.</param>
    /// <param name="index">The index of the vertex.</param>
    public void EditColor(PanelRenderingMesh panel, int index)
    {
        if (!panel.Mesh.HasColors || !panel.Mesh.HasNormals)
            GenerateMissingVertexData(panel.Mesh);

        if (ModifierKeys == EditorKey.Alt)
        {
            SetVertexColor(panel.Mesh.VertexColors[index].ToDrawingColor());
            return;
        }

        panel.Mesh.VertexColors[index] = _vertexColor.ToFloat3Color();
        _context.Changes.MarkEdited();
        panel.InvalidateVertexColors();
    }

    private void ReadWeight(PanelRenderingMesh panel, int index)
    {
        if (_context.PanelWithMesh is null || panel.CurrentElement == -1)
            return;

        var weight = MeshVertexWeight.From(panel.Mesh.VertexWeights[index]);
        WeightIndex1 = weight.Bone0;
        WeightIndex2 = weight.Bone1;
        WeightIndex3 = weight.Bone2;
        WeightIndex4 = weight.Bone3;
        WeightValue1 = weight.Weight0;
        WeightValue2 = weight.Weight1;
        WeightValue3 = weight.Weight2;
        WeightValue4 = weight.Weight3;
    }

    private void GenerateMissingVertexData(WadMesh mesh)
    {
        if (!mesh.GenerateMissingVertexData())
            return;

        // The data is new in the mesh, whatever the caller does next, and an Alt-click on a vertex pushes no undo of its own.
        _context.Changes.MarkEdited();
        _context.Notifications.Notify("Missing vertex data was automatically generated for this mesh.", PopupType.Info);
    }

    private void SetVertexColor(Drawing.Color color)
    {
        _vertexColor = color;
        VertexColorBrush = new Media.SolidColorBrush(Media.Color.FromRgb(color.R, color.G, color.B));
    }

    // ---- Vertex remap / autofit ----

    [RelayCommand]
    private void RemapVertex()
    {
        if (_context.PanelWithMesh is not { } panel || panel.CurrentElement == -1)
            return;

        if ((int)VertexNum == panel.CurrentElement)
        {
            _context.Notifications.Notify("Please specify other vertex number.", PopupType.Error);
            return;
        }

        var newVertexIndex = (int)VertexNum;

        if (newVertexIndex >= panel.Mesh.VertexPositions.Count)
        {
            _context.Notifications.Notify("Please specify index between 0 and " + (panel.Mesh.VertexPositions.Count - 1) + ".", PopupType.Error);
            VertexNum = panel.CurrentElement;
            return;
        }

        _context.Undo.PushMeshChanged(panel);
        var count = MeshVertexEdits.Remap(panel.Mesh, panel.CurrentElement, newVertexIndex);

        if (count <= 0)
            return;

        _context.Session.Target.Document.MarkUnsaved();
        var message = "Successfully replaced vertex " + panel.CurrentElement + " with " + newVertexIndex + " in " + count + " faces.";

        if (newVertexIndex > panel.SafeVertexRemapLimit)
            _context.Notifications.Notify(message + "\nSpecified vertex number is out of recommended bounds. Glitches may happen in game.", PopupType.Warning);
        else
            _context.Notifications.Notify(message, PopupType.Info);

        panel.CurrentElement = newVertexIndex;
    }

    [RelayCommand]
    private void FindVertex()
    {
        if (_context.PanelWithMesh is not { } panel)
            return;

        var newVertexIndex = (int)VertexNum;

        if (newVertexIndex >= panel.Mesh.VertexPositions.Count)
        {
            _context.Notifications.Notify("Please specify index between 0 and " + (panel.Mesh.VertexPositions.Count - 1) + ".", PopupType.Error);
            return;
        }

        panel.CurrentElement = newVertexIndex;
    }

    [RelayCommand]
    private void AutoFit()
    {
        if (_context.PanelWithMesh is not { } panel)
            return;

        if (panel.Mesh.VertexPositions.Count < panel.SafeVertexRemapLimit)
        {
            _context.Notifications.Notify("Vertex count is lower than remap limit. No auto-fitting is needed.", PopupType.Info);
            return;
        }

        _context.Undo.PushMeshChanged(panel);
        int count = MeshVertexEdits.AutoFit(panel.Mesh, panel.SafeVertexRemapLimit);

        if (count == 0)
            _context.Notifications.Notify("No vertices were auto-fitted. Possibly mesh is already remapped or contains no holes.", PopupType.Warning);
        else
            _context.Notifications.Notify("Auto-fitted " + count + " vertices.", PopupType.Info);

        panel.InvalidateMesh();
    }

    // ---- Vertex effects / weights / colors ----

    [RelayCommand]
    private void ApplyEffectsToAll()
    {
        if (_context.PanelWithMesh is not { EditingMode: MeshEditingMode.VertexEffects } panel)
            return;

        _context.Undo.PushMeshChanged(panel);
        GenerateMissingVertexData(panel.Mesh);
        MeshVertexEdits.SetAllAttributes(panel.Mesh, new VertexAttributes { Glow = (int)Glow, Move = (int)Move });
        panel.InvalidateMesh();
    }

    [RelayCommand]
    private void ApplyWeightsToAll()
    {
        if (_context.PanelWithMesh is not { EditingMode: MeshEditingMode.VertexWeights } panel)
            return;

        _context.Undo.PushMeshChanged(panel);
        GenerateMissingVertexData(panel.Mesh);
        MeshVertexEdits.SetAllWeights(panel.Mesh, Weight);
        panel.ColorizeVertexWeights();
        panel.Invalidate();
    }

    [RelayCommand]
    private void RecalcNormals()
        => RecalculateNormals(weighted: true);

    [RelayCommand]
    private void RecalcNormalsAvg()
        => RecalculateNormals(weighted: false);

    private void RecalculateNormals(bool weighted)
    {
        if (_context.PanelWithMesh is not { EditingMode: MeshEditingMode.VertexColorsAndNormals } panel)
            return;

        _context.Undo.PushMeshChanged(panel);
        panel.Mesh.CalculateNormals(weighted);
        panel.InvalidateMesh();
    }

    [RelayCommand]
    private void ApplyShadesToAll()
    {
        if (_context.PanelWithMesh is not { EditingMode: MeshEditingMode.VertexColorsAndNormals } panel)
            return;

        _context.Undo.PushMeshChanged(panel);
        GenerateMissingVertexData(panel.Mesh);
        MeshVertexEdits.SetAllColors(panel.Mesh, _vertexColor.ToFloat3Color());
        panel.InvalidateVertexColors();
    }

    [RelayCommand]
    private void ConvertFromShades()
    {
        if (_context.PanelWithMesh is not { } panel)
            return;

        _context.Undo.PushMeshChanged(panel);
        MeshVertexEdits.ConvertShadesToEffects(panel.Mesh);
        panel.InvalidateMesh();
    }

    [RelayCommand]
    private void PickColor()
    {
        var selected = _colorPickerService.PickColor(_vertexColor.ToFloat3Color(), color => SetVertexColor(color.ToDrawingColor()));

        if (selected is { } color)
            SetVertexColor(color.ToDrawingColor());
    }
}
