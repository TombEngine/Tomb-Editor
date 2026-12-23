#nullable enable

using WadTool.Documents;
using WadTool.Editors;

namespace WadTool.Features.Dialogs.MeshEditor;

/// <summary>
/// What a mesh editor changed, which decides what accepting it tells its wad. An edit is an undo step that can be undone or redone, a change that pushes no step of the editor
/// (the hidden flag, vertex data that the editor generated or painted, a texture replaced in every mesh), or a mesh that took the place of another in its object.
/// </summary>
public sealed class MeshEditorChanges
{
    private bool _replacedMesh;

    /// <summary>Gets a value indicating whether the editor edited its mesh, which the title of a single-mesh editor shows and closing it asks about.</summary>
    public bool HasEdits { get; private set; }

    /// <summary>Records an edit that pushed no undo step of the editor.</summary>
    public void MarkEdited()
        => HasEdits = true;

    /// <summary>
    /// Records a change of the undo stack of the editor: only a step that can be undone or redone is an edit, since the stack also announces that it forgot its steps, at every
    /// change of the selected mesh.
    /// </summary>
    /// <param name="message">The change of the stack.</param>
    public void OnUndoStackChanged(UndoStackChangedMessage message)
    {
        if (message.UndoPossible || message.RedoPossible)
            HasEdits = true;
    }

    /// <summary>Records that a mesh was put into its object; it counts when the object held another mesh there.</summary>
    /// <param name="replaced">Whether the object held another mesh.</param>
    public void MarkPut(bool replaced)
        => _replacedMesh |= replaced;

    /// <summary>
    /// Tells the document state of the wad about an accepted editor: it marks the wad unsaved and reports a change only when the editor edited something, so an editor that closes
    /// with no edit leaves the unsaved mark and the undo history of the wad alone.
    /// </summary>
    /// <param name="document">The document state of the wad of the editor.</param>
    public void Commit(WadDocumentState document)
    {
        if (!HasEdits && !_replacedMesh)
            return;

        document.MarkUnsaved();
        document.NotifyChanged();
    }
}
