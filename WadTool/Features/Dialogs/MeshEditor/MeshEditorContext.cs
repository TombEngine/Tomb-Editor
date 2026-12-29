#nullable enable

using System;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF;
using WadTool.Controls;
using WadTool.Notifications;
using WadTool.Operations;
using WadTool.Sessions;

namespace WadTool.Features.Dialogs.MeshEditor;

/// <summary>
/// What the parts of one mesh editor share: its session, the wad it edits, its undo stack and notifications, the record of its changes, and the two viewports once its window
/// attached them.
/// </summary>
internal sealed class MeshEditorContext
{
    /// <summary>Initializes a new instance of the <see cref="MeshEditorContext"/> class.</summary>
    /// <param name="session">The editor session.</param>
    /// <param name="notifications">The notifications of the editor window.</param>
    public MeshEditorContext(EditorSession session, NotificationService notifications)
    {
        Tree = new MeshEditorTree(session.Target.Wad);
        Session = session;
        Undo = WadToolUndoManager.Of(session);
        Notifications = notifications;
    }

    /// <summary>Gets the editor session.</summary>
    public EditorSession Session { get; }

    /// <summary>Gets the wad that the editor edits.</summary>
    public Wad2 Wad => Session.Target.Wad;

    /// <summary>Gets the mesh list of the tree mode. Its current node is the place of the mesh that the viewport shows.</summary>
    public MeshEditorTree Tree { get; }

    /// <summary>Gets or sets what shows the mesh of another node of the list. An undo step needs it when it changes a mesh that is not shown.</summary>
    public Action<MeshEditorTreeNode>? ShowNode { get; set; }

    /// <summary>Gets the undo stack of the editor.</summary>
    public WadToolUndoManager Undo { get; }

    /// <summary>Gets the notifications of the editor window.</summary>
    public NotificationService Notifications { get; }

    /// <summary>Gets what the editor changed.</summary>
    public MeshEditorChanges Changes { get; } = new();

    /// <summary>Gets the viewport of the mesh, or <see langword="null"/> until the window attached it.</summary>
    public PanelRenderingMesh? Panel { get; private set; }

    /// <summary>Gets the texture map, or <see langword="null"/> until the window attached it.</summary>
    public PanelTextureMap? TextureMap { get; private set; }

    /// <summary>Gets the active window, which owns the dialogs and message boxes of the editor.</summary>
    public IWindowOwner Owner => WPFUtils.GetWindowOwner();

    /// <summary>Gets the viewport when it shows a mesh with vertices, which every edit of a mesh needs, or <see langword="null"/>.</summary>
    public PanelRenderingMesh? PanelWithMesh
        => Panel?.Mesh is { VertexPositions.Count: > 0 } ? Panel : null;

    /// <summary>Attaches the viewports of the window.</summary>
    /// <param name="panel">The viewport of the mesh.</param>
    /// <param name="textureMap">The texture map.</param>
    public void Attach(PanelRenderingMesh panel, PanelTextureMap textureMap)
    {
        Panel = panel;
        TextureMap = textureMap;
    }

    /// <summary>Records the mesh of the viewport as an undo step, before an edit changes it or puts another mesh into its place.</summary>
    public void PushMeshChanged()
    {
        if (Panel?.Mesh is { } mesh)
            Undo.Push(new MeshContentStep(this, Tree.CurrentNode, mesh));
    }

    /// <summary>Puts an imported mesh into the place of the shown one, as an undo step, and tells when the collision boxes of its moveable no longer fit.</summary>
    /// <param name="mesh">The imported mesh.</param>
    public void PutImportedMesh(WadMesh mesh)
    {
        if (Panel is null)
            return;

        var moveable = Tree.CurrentMoveable;
        var oldMeshes = moveable?.Meshes;

        PushMeshChanged();
        Panel.Mesh = mesh;

        // An editor of a single mesh has no node, and the window that opened it warns.
        if (Tree.CurrentNode is not null)
            Changes.MarkPut(Tree.Put(mesh));

        if (moveable is not null && oldMeshes is not null && AnimationBoxFit.Describe(Wad, moveable, oldMeshes) is { } warning)
            Notifications.Notify(warning, PopupType.Warning);
    }

    /// <summary>Hides a mesh or shows it again, as an undo step.</summary>
    /// <param name="mesh">The mesh of the viewport.</param>
    /// <param name="hidden">Whether the mesh is hidden.</param>
    public void SetHidden(WadMesh mesh, bool hidden)
    {
        Undo.Push(new MeshHiddenStep(this, Tree.CurrentNode, mesh));
        mesh.Hidden = hidden;
        Changes.MarkEdited();
    }

    /// <summary>Shows the place of a mesh that an undo step changes, unless the editor shows it already.</summary>
    /// <param name="node">The node of the mesh, or <see langword="null"/> in an editor of one mesh.</param>
    public void Show(MeshEditorTreeNode? node)
    {
        if (node is not null && node != Tree.CurrentNode)
            ShowNode?.Invoke(node);
    }

    /// <summary>Gets the mesh that is in a place now.</summary>
    /// <param name="node">The node of the mesh, or <see langword="null"/> in an editor of one mesh.</param>
    /// <returns>The mesh.</returns>
    public WadMesh? MeshIn(MeshEditorTreeNode? node)
        => node == Tree.CurrentNode ? Panel?.Mesh : node?.WadMesh;
}
