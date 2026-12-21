#nullable enable

using TombLib.Services;
using TombLib.Wad;
using TombLib.WPF;
using WadTool.Controls;
using WadTool.Notifications;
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
        Session = session;
        Undo = WadToolUndoManager.Of(session);
        Notifications = notifications;
    }

    /// <summary>Gets the editor session.</summary>
    public EditorSession Session { get; }

    /// <summary>Gets the wad that the editor edits.</summary>
    public Wad2 Wad => Session.Target.Wad;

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
}
