#nullable enable

using TombLib.Services;
using TombLib.Wad;
using WadTool.Sessions;

namespace WadTool.Services;

/// <summary>
/// Opens the item editors of WadTool, each in an editor session of its own: the session begins before the window shows and ends when the window closes, with the undo stack,
/// the messenger and the tool windows of the editor. The editors are modal: every method returns when the window has closed.
/// </summary>
/// <remarks>A test registers a fake, which counts the requests and plays what an editor does while it is open.</remarks>
public interface IEditorLauncher
{
    /// <summary>
    /// Opens the editor of the object that the main selection names in the destination wad: the static editor for a static, the animation editor for a moveable and the sprite
    /// sequence editor for a sprite sequence. An accepted editor reports a change of the wad. Nothing opens for an object of the source wad, or without one.
    /// </summary>
    /// <returns>Whether the user accepted the editor; <see langword="false"/> when none opened.</returns>
    bool EditObject();

    /// <summary>Opens the skeleton editor for the moveable that the main selection names in the destination wad; an accepted editor reports a change of the wad.</summary>
    /// <returns>Whether the user accepted the editor; <see langword="false"/> when none opened.</returns>
    bool EditSkeleton();

    /// <summary>Opens the mesh editor on the meshes of the destination wad, which it edits in place and reports itself; nothing opens without a destination.</summary>
    /// <param name="focusObjectId">The object that the editor starts on, or <see langword="null"/> for the first.</param>
    void ShowMeshEditor(IWadObjectId? focusObjectId);

    /// <summary>Opens the mesh editor on one mesh that a parent editor gives, in a session nested in the session of the parent.</summary>
    /// <param name="parent">The editor session of the parent editor.</param>
    /// <param name="mesh">The mesh to edit, a copy that the parent owns.</param>
    /// <param name="owner">The window of the parent editor.</param>
    /// <returns>The edited mesh when the user accepts the editor, or <see langword="null"/>.</returns>
    WadMesh? EditMesh(EditorSession parent, WadMesh mesh, IWindowOwner owner);

    /// <summary>Opens the mesh editor without its editing tools, to choose a mesh of the wad of a parent editor, in a session nested in the session of the parent.</summary>
    /// <param name="parent">The editor session of the parent editor.</param>
    /// <param name="owner">The window of the parent editor.</param>
    /// <returns>The chosen mesh when the user accepts the editor, or <see langword="null"/>.</returns>
    WadMesh? ChooseMesh(EditorSession parent, IWindowOwner owner);
}
