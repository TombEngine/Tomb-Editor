#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TombLib.Graphics;
using WadTool.Controls;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>The bones of the edited moveable: the selected one, whose mesh the 3D view selects too, and the ones that a bounding box is calculated from.</summary>
public sealed partial class AnimationEditorSkeleton : ObservableObject
{
    private readonly AnimationEditorContext _context;
    private readonly AnimationEditorKeyFrame _keyFrame;

    // Whether the list follows a mesh that was picked in the 3D view, which has it selected then.
    private bool _isFollowing;

    [ObservableProperty] private MeshBoneItem? _selectedBoneItem;

    /// <summary>Initializes the bones of an editor.</summary>
    /// <param name="context">What the parts of the editor share.</param>
    /// <param name="keyFrame">The fields that show the rotation of the selected bone.</param>
    internal AnimationEditorSkeleton(AnimationEditorContext context, AnimationEditorKeyFrame keyFrame)
    {
        _context = context;
        _keyFrame = keyFrame;
    }

    /// <summary>Gets the bones.</summary>
    public ObservableCollection<MeshBoneItem> Bones { get; } = [];

    /// <summary>Gets the indices of the bones that a bounding box is calculated from.</summary>
    /// <returns>The indices.</returns>
    public List<int> GetChecked()
        => [.. Bones.Where(static bone => bone.Checked).Select(static bone => bone.Index)];

    /// <summary>Reads the bones of the model.</summary>
    /// <param name="model">The model of the 3D view.</param>
    public void Read(AnimationPose model)
    {
        Bones.Clear();

        for (int i = 0; i < model.Bones.Count; i++)
            Bones.Add(new MeshBoneItem(i, model.Bones[i].Name));
    }

    /// <summary>Selects the bone of a mesh that was picked in the 3D view.</summary>
    /// <param name="picked">The mesh and its model.</param>
    public void Follow(AnimationMeshSelectedEventArgs picked)
    {
        int index = picked.Mesh is null ? -1 : picked.Model.Meshes.IndexOf(picked.Mesh);

        _isFollowing = true;
        SelectedBoneItem = Bones.FirstOrDefault(bone => bone.Index == index);
        _isFollowing = false;
    }

    partial void OnSelectedBoneItemChanged(MeshBoneItem? value)
    {
        if (_isFollowing || value is null || _context.Panel is not { } panel)
            return;

        panel.SelectedMesh = panel.Model.Meshes[value.Index];
        _keyFrame.Read();
        panel.Invalidate();
    }
}
