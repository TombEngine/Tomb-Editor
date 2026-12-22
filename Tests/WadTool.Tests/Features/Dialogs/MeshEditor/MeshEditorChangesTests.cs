using TombLib.Wad;
using WadTool.Documents;
using WadTool.Editors;
using WadTool.Features.Dialogs.MeshEditor;
using WadTool.Tests.Characterization;

namespace WadTool.Tests.Features.Dialogs.MeshEditor;

/// <summary>
/// What accepting a mesh editor tells its wad: an editor whose undo stack only forgot its steps leaves the wad saved, and an undo step, an edit without a step, or a mesh that
/// took the place of another marks it unsaved.
/// </summary>
[TestClass]
public sealed class MeshEditorChangesTests
{
    [TestMethod]
    public void AnEditorWhoseUndoStackOnlyForgotItsStepsLeavesTheWadSaved()
    {
        using var scope = new ToolScope();
        scope.Wads.Destination = new Wad2();
        var document = WadDocumentState.Of(scope.Workspace.Destination!);
        var changes = new MeshEditorChanges();
        document.MarkSaved();

        changes.OnUndoStackChanged(new UndoStackChangedMessage(false, false));
        changes.MarkPut(replaced: false);
        changes.Commit(document);

        Assert.IsFalse(changes.HasEdits);
        Assert.IsFalse(document.HasUnsavedChanges);
    }

    [TestMethod]
    public void AnUndoStep_AnEditWithoutAStep_OrAReplacedMeshMarksTheWadUnsaved()
    {
        Assert.IsTrue(Commit(changes => changes.OnUndoStackChanged(new UndoStackChangedMessage(false, true))));
        Assert.IsTrue(Commit(changes => changes.MarkEdited()));
        Assert.IsTrue(Commit(changes => changes.MarkPut(replaced: true)));
    }

    private static bool Commit(Action<MeshEditorChanges> change)
    {
        using var scope = new ToolScope();
        scope.Wads.Destination = new Wad2();
        var document = WadDocumentState.Of(scope.Workspace.Destination!);
        var changes = new MeshEditorChanges();
        document.MarkSaved();

        change(changes);
        changes.Commit(document);

        return document.HasUnsavedChanges;
    }
}
