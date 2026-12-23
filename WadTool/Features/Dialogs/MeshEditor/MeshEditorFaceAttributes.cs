#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.ObjectModel;
using TombLib.Input;
using TombLib.LevelData.Engines;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.MeshEditing;
using TombLib.WPF.Input;
using WadTool.Controls;

namespace WadTool.Features.Dialogs.MeshEditor;

/// <summary>
/// The face attributes mode of the mesh editor: which of the texture, the blending and the sheen a click on a face writes, and their values. A click paints the face (Ctrl
/// mirrors its texture, Shift turns it), Alt reads the values from it, and Apply to all paints every face.
/// </summary>
public sealed partial class MeshEditorFaceAttributes : ObservableObject
{
    private readonly MeshEditorContext _context;
    private readonly MeshEditorTextureList _textureList;

    [ObservableProperty] private bool _applyTexture = true;
    [ObservableProperty] private bool _applyBlend = true;
    [ObservableProperty] private bool _applySheen = true;
    [ObservableProperty] private double _shineStrength;
    [ObservableProperty] private int _blendModeIndex;
    [ObservableProperty] private bool _doubleSided;

    /// <summary>Initializes the face attributes mode of an editor.</summary>
    /// <param name="context">What the parts of the editor share.</param>
    /// <param name="textureList">The texture list, whose selection a face takes and which shows the texture that Alt reads from a face.</param>
    internal MeshEditorFaceAttributes(MeshEditorContext context, MeshEditorTextureList textureList)
    {
        _context = context;
        _textureList = textureList;

        foreach (BlendMode mode in EngineSpec.OfOrUnknown(context.Wad.GameVersion).Textures.WadBlendModes)
            BlendModes.Add(mode.UserName());
    }

    /// <summary>Raised after every face of the mesh was painted.</summary>
    public event Action? FacesPainted;

    /// <summary>Gets the names of the blend modes of the game of the wad, in the order of <see cref="BlendModeIndex"/>.</summary>
    public ObservableCollection<string> BlendModes { get; } = new();

    private static EditorKey ModifierKeys => KeyboardState.ModifierKeys;

    private FaceAttributes Attributes
        => new(ApplySheen, (byte)ShineStrength, ApplyBlend, TextureExtensions.ToBlendMode(BlendModeIndex), DoubleSided);

    /// <summary>Selects the first blend mode when none is selected.</summary>
    public void EnsureBlendMode()
    {
        if (BlendModeIndex == -1)
            BlendModeIndex = 0;
    }

    /// <summary>Paints a clicked face, or reads the applied values from it with Alt.</summary>
    /// <param name="panel">The viewport of the mesh.</param>
    /// <param name="index">The index of the face.</param>
    public void Edit(PanelRenderingMesh panel, int index)
    {
        if (_context.TextureMap is not { } map)
            return;

        var face = panel.Mesh.Polys[index];

        if (ModifierKeys == EditorKey.Alt)
        {
            Read(face);
            return;
        }

        var textureEdit = FaceTextureEdit.Keep;

        if (ApplyTexture)
        {
            if (ModifierKeys == EditorKey.None)
            {
                if ((map.VisibleTexture?.IsAvailable ?? false) && map.SelectedTexture != TextureArea.None)
                    textureEdit = FaceTextureEdit.Assign;
            }
            else if (ModifierKeys == EditorKey.Control)
            {
                textureEdit = FaceTextureEdit.Mirror;
            }
            else if (ModifierKeys == EditorKey.Shift)
            {
                textureEdit = FaceTextureEdit.Rotate;
            }
        }

        panel.Mesh.Polys[index] = MeshFaceEdits.Paint(face, Attributes, textureEdit, map.SelectedTexture);
        panel.InvalidateFaceAttributes();
    }

    private void Read(WadPolygon face)
    {
        if (ApplySheen)
            ShineStrength = face.ShineStrength;

        if (ApplyBlend)
        {
            var blendModeIndex = face.Texture.BlendMode.ToUserIndex();

            if (blendModeIndex < BlendModes.Count)
                BlendModeIndex = blendModeIndex;

            DoubleSided = face.Texture.DoubleSided;
        }

        if (ApplyTexture)
            _textureList.Select(face.Texture);
    }

    [RelayCommand]
    private void ApplyToAllFaces()
    {
        if (_context.PanelWithMesh is not { EditingMode: MeshEditingMode.FaceAttributes } panel)
            return;

        _context.Undo.PushMeshChanged(panel);

        TextureArea? texture = ApplyTexture && _context.TextureMap is { } map && map.SelectedTexture != TextureArea.None ? map.SelectedTexture : null;
        MeshFaceEdits.PaintAll(panel.Mesh, Attributes, texture);

        FacesPainted?.Invoke();
        panel.InvalidateMesh();
    }
}
