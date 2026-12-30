#nullable enable

using System;
using TombEditor.Documents;
using TombEditor.Navigation;
using TombEditor.Sessions;
using TombEditor.Triggers;
using TombLib.LevelData;

namespace TombEditor.Features.Dialogs.EventSetEditor;

/// <summary>
/// What the event set editor does to the open level besides writing to the event sets. The window stays open beside the main window until another level is opened, so the level is asked for at
/// each use.
/// </summary>
/// <param name="sessions">Holds the open level.</param>
/// <param name="document">Announces what changed.</param>
/// <param name="undo">The undo history.</param>
/// <param name="deletion">Deletes event sets.</param>
/// <param name="navigation">Shows objects of the level.</param>
internal sealed class EventSetEditorLevel(
    ILevelSessionHost sessions,
    ICurrent<ILevelDocument> document,
    ICurrent<EditorUndoManager> undo,
    ICurrent<EventSetDeletion> deletion,
    ICurrent<RoomNavigation> navigation)
{
    /// <summary>Gets the open level.</summary>
    public Level Level
        => sessions.Current!.Level;

    /// <summary>Gets a value that tells whether the level has changes that were not saved.</summary>
    public bool HasUnsavedChanges
        => document.Value.HasUnsavedChanges;

    /// <summary>Gets the number that is another one after each change and each save of the level.</summary>
    public int ChangeNumber
        => document.Value.ChangeNumber;

    /// <summary>Tells the editor that something in the event sets changed while the window goes on with them, which is no reason to read them again.</summary>
    public void MarkChanged()
        => document.Value.MarkChanged();

    /// <summary>Marks the level as saved, for a window that took back all that happened since.</summary>
    public void MarkSaved()
        => document.Value.MarkSaved();

    /// <summary>Refuses undo and redo until the result is disposed.</summary>
    /// <param name="reason">What the user is told instead.</param>
    /// <returns>What ends it.</returns>
    public IDisposable BlockUndo(string reason)
        => undo.Value.BlockUndo(reason);

    /// <summary>Makes one undo step of what changed since a snapshot, if anything did.</summary>
    /// <param name="before">The event sets before the changes.</param>
    public void PushChanges(EventSetsSnapshot before)
        => undo.Value.PushEventSetsChanged(before);

    /// <summary>Deletes an event set, which is no undo step of its own.</summary>
    /// <param name="eventSet">The event set.</param>
    public void Delete(EventSet eventSet)
        => deletion.Value.Delete(eventSet, recordUndo: false);

    /// <summary>Tells the editor that a volume changed.</summary>
    /// <param name="volume">The volume.</param>
    public void AnnounceVolumeChange(VolumeInstance volume)
        => document.Value.AnnounceObjectChange(volume, ObjectChangeType.Change);

    /// <summary>Tells the editor that the event sets changed.</summary>
    public void AnnounceEventSetsChange()
        => document.Value.AnnounceEventSetsChange();

    /// <summary>Tells the editor that the level has another script.</summary>
    public void AnnounceScriptChange()
        => document.Value.AnnounceLoadedScriptsChange();

    /// <summary>Selects an object and shows it in the 3D view.</summary>
    /// <param name="instance">The object.</param>
    public void Show(ObjectInstance instance)
        => navigation.Value.ShowObject(instance);
}
