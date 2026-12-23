#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Numerics;
using TombLib;

namespace WadTool.Features.Dialogs.MeshEditor;

/// <summary>The sphere mode of the mesh editor: the bounding sphere of the mesh, typed in or recalculated from its vertices. Each change of a field is one undo step.</summary>
public sealed partial class MeshEditorSphere : ObservableObject
{
    private readonly MeshEditorContext _context;
    private bool _readingValues;

    [ObservableProperty] private double _sphereX, _sphereY, _sphereZ, _sphereRadius;

    /// <summary>Initializes the sphere mode of an editor.</summary>
    /// <param name="context">What the parts of the editor share.</param>
    internal MeshEditorSphere(MeshEditorContext context)
        => _context = context;

    /// <summary>Reads the bounding sphere of the mesh into the fields, without an undo step.</summary>
    public void Read()
    {
        if (_context.PanelWithMesh is not { } panel)
            return;

        _readingValues = true;
        SphereX = panel.Mesh.BoundingSphere.Center.X;
        SphereY = panel.Mesh.BoundingSphere.Center.Y;
        SphereZ = panel.Mesh.BoundingSphere.Center.Z;
        SphereRadius = Math.Abs(panel.Mesh.BoundingSphere.Radius);
        _readingValues = false;
    }

    partial void OnSphereXChanged(double value)
        => Apply();

    partial void OnSphereYChanged(double value)
        => Apply();

    partial void OnSphereZChanged(double value)
        => Apply();

    partial void OnSphereRadiusChanged(double value)
        => Apply();

    private void Apply()
    {
        if (_readingValues || _context.PanelWithMesh is not { } panel)
            return;

        _context.Undo.PushMeshChanged(panel);
        panel.Mesh.BoundingSphere = new BoundingSphere(new Vector3((float)SphereX, (float)SphereY, (float)SphereZ), (float)SphereRadius);
        panel.InvalidateMesh();
    }

    [RelayCommand]
    private void ResetSphere()
    {
        if (_context.PanelWithMesh is not { } panel)
            return;

        _context.Undo.PushMeshChanged(panel);
        panel.Mesh.BoundingSphere = panel.Mesh.CalculateBoundingSphere();
        panel.InvalidateMesh();
        Read();
    }
}
