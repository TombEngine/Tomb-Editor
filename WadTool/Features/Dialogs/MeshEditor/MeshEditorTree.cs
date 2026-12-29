#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TombLib;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.MeshEditing;

namespace WadTool.Features.Dialogs.MeshEditor;

/// <summary>
/// The mesh list of the mesh editor in its tree mode: the meshes of every moveable (with its skin) and static of the wad, the search by name, the search for a texture area, and
/// the mesh that the editor shows, which goes back into its object.
/// </summary>
public sealed partial class MeshEditorTree : ObservableObject
{
    private readonly Wad2 _wad;
    private int _searchIndex = -1;

    [ObservableProperty]
    private string _searchText = string.Empty;

    /// <summary>Initializes a new instance of the <see cref="MeshEditorTree"/> class.</summary>
    /// <param name="wad">The wad whose meshes are listed.</param>
    public MeshEditorTree(Wad2 wad)
        => _wad = wad;

    /// <summary>Raised when the view should scroll the selected node into view.</summary>
    public event Action? EnsureSelectionVisible;

    /// <summary>Gets the two groups of the list, the moveables and the statics.</summary>
    public ObservableCollection<MeshEditorTreeNode> RootNodes { get; } = new();

    /// <summary>Gets or sets the node of the mesh that the editor shows, or <see langword="null"/> before the first mesh is selected.</summary>
    public MeshEditorTreeNode? CurrentNode { get; set; }

    /// <summary>Gets the moveable of the wad that has the mesh of the current node, or <see langword="null"/> for a static and without a node.</summary>
    public WadMoveable? CurrentMoveable => CurrentNode?.ObjectId is WadMoveableId id && _wad.Moveables.TryGetValue(id, out var moveable) ? moveable : null;

    /// <summary>Gets the nodes of the meshes, in the order of the list.</summary>
    public IEnumerable<MeshEditorTreeNode> Leaves
    {
        get
        {
            static IEnumerable<MeshEditorTreeNode> Walk(MeshEditorTreeNode node)
            {
                if (node.IsMesh)
                    yield return node;

                foreach (var leaf in node.Children.SelectMany(Walk))
                    yield return leaf;
            }

            return RootNodes.SelectMany(Walk);
        }
    }

    /// <summary>Lists the meshes of the wad: a node per moveable with a node per bone and one for the skin, and a node per static with its mesh. Every node starts collapsed.</summary>
    public void Build()
    {
        RootNodes.Clear();

        var moveablesNode = new MeshEditorTreeNode("Moveables");

        foreach (var moveable in _wad.Moveables)
        {
            var moveableNode = new MeshEditorTreeNode(moveable.Key.ToString(_wad.GameVersion));
            var meshes = moveable.Value.Meshes;

            for (int i = 0; i < meshes.Count; i++)
                moveableNode.Children.Add(new MeshEditorTreeNode(meshes[i].Name, moveable.Key, i, meshes[i]));

            if (moveable.Value.Skin is not null)
                moveableNode.Children.Add(new MeshEditorTreeNode(moveable.Value.Skin.Name, moveable.Key, meshes.Count, moveable.Value.Skin, isSkin: true));

            moveablesNode.Children.Add(moveableNode);
        }

        RootNodes.Add(moveablesNode);

        var staticsNode = new MeshEditorTreeNode("Statics");

        foreach (var staticMesh in _wad.Statics)
        {
            var staticNode = new MeshEditorTreeNode(staticMesh.Key.ToString(_wad.GameVersion));
            staticNode.Children.Add(new MeshEditorTreeNode(staticMesh.Value.Mesh.Name, staticMesh.Key, 0, staticMesh.Value.Mesh));
            staticsNode.Children.Add(staticNode);
        }

        RootNodes.Add(staticsNode);
    }

    /// <summary>Selects the first mesh of an object, expands the way to it and scrolls it into view; nothing happens when the list has no mesh of the object.</summary>
    /// <param name="id">The id of the moveable or static.</param>
    public void Focus(IWadObjectId id)
    {
        var leaf = Leaves.FirstOrDefault(node => IsMeshOf(node, id));

        if (leaf is null)
            return;

        Show(leaf);
    }

    /// <summary>Expands the way to a node, selects it and scrolls it into view.</summary>
    /// <param name="node">The node.</param>
    public void Show(MeshEditorTreeNode node)
    {
        Select(node);
        ShowSelection();
    }

    /// <summary>Expands the way to a node and selects it.</summary>
    /// <param name="target">The node.</param>
    public void Select(MeshEditorTreeNode target)
    {
        bool Visit(MeshEditorTreeNode node)
        {
            if (ReferenceEquals(node, target))
                return true;

            foreach (var child in node.Children)
            {
                if (!Visit(child))
                    continue;

                node.IsExpanded = true;
                return true;
            }

            return false;
        }

        foreach (var root in RootNodes)
        {
            if (Visit(root))
                break;
        }

        target.IsSelected = true;
    }

    /// <summary>Asks the view to scroll the selected node into view.</summary>
    public void ShowSelection()
        => EnsureSelectionVisible?.Invoke();

    /// <summary>
    /// Puts a mesh into the place of the current node in its object, and the node takes it. Nothing happens before the first mesh is selected, or when the wad no longer has the
    /// object.
    /// </summary>
    /// <param name="mesh">The mesh that the editor shows.</param>
    /// <returns>Whether the object held another mesh in that place.</returns>
    public bool Put(WadMesh mesh)
    {
        if (CurrentNode?.ObjectId is not { } id || ObjectMeshes.Put(_wad, id, CurrentNode.MeshIndex, mesh) is not { } replaced)
            return false;

        CurrentNode.WadMesh = mesh;
        return replaced;
    }

    /// <summary>Shows the name of a mesh on every node of it, after the mesh was renamed.</summary>
    /// <param name="mesh">The mesh.</param>
    public void Rename(WadMesh mesh)
    {
        foreach (var leaf in Leaves)
        {
            if (leaf.WadMesh == mesh)
                leaf.Text = mesh.Name;
        }
    }

    /// <summary>Finds the next mesh after the current one, wrapping around, with a face whose texture area of <paramref name="texture"/> overlaps <paramref name="area"/>.</summary>
    /// <param name="texture">The texture.</param>
    /// <param name="area">The area of the texture, in pixels.</param>
    /// <returns>The node of the mesh and the index of the face, or <see langword="null"/> when no mesh has one.</returns>
    public (MeshEditorTreeNode Node, int Face)? FindTexture(Texture? texture, Rectangle2 area)
    {
        var leaves = Leaves.ToList();
        int start = leaves.FindIndex(node => node == CurrentNode) + 1;

        if (MeshTextures.FindFace(leaves.Select(node => node.WadMesh).ToList(), start, texture, area) is not { } found)
            return null;

        return (leaves[found.Mesh], found.Face);
    }

    // Selects the next node, of any kind, whose text holds the search text; after the last match the search starts again at the top.
    [RelayCommand]
    private void Search()
    {
        if (string.IsNullOrEmpty(SearchText))
            return;

        var allNodes = new List<MeshEditorTreeNode>();

        void Collect(MeshEditorTreeNode node)
        {
            allNodes.Add(node);

            foreach (var child in node.Children)
                Collect(child);
        }

        foreach (var root in RootNodes)
            Collect(root);

        for (int i = _searchIndex + 1; i <= allNodes.Count; i++)
        {
            if (i == allNodes.Count)
            {
                if (_searchIndex == -1)
                    break;

                i = -1;
                _searchIndex = -1;
                continue;
            }

            if (allNodes[i].Text.IndexOf(SearchText, StringComparison.OrdinalIgnoreCase) != -1)
            {
                _searchIndex = i;
                break;
            }
        }

        if (_searchIndex == -1)
            return;

        Show(allNodes[_searchIndex]);
    }

    private static bool IsMeshOf(MeshEditorTreeNode node, IWadObjectId id)
    {
        return (id, node.ObjectId) switch
        {
            (WadStaticId wanted, WadStaticId listed) => wanted.TypeId == listed.TypeId,
            (WadMoveableId wanted, WadMoveableId listed) => wanted.TypeId == listed.TypeId,
            _ => false
        };
    }
}
