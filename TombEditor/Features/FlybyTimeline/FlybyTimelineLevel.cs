#nullable enable

using System.Collections.Generic;
using TombEditor.Commands.Objects;
using TombEditor.Documents;
using TombEditor.Features.Dialogs;
using TombEditor.Picks;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Services;

namespace TombEditor.Features.FlybyTimeline;

/// <summary>What the flyby timeline does with the open level: it shows, selects, changes and deletes the flyby cameras.</summary>
/// <param name="document">The document of the open level.</param>
/// <param name="selection">The selection of the open level.</param>
/// <param name="picks">What the user picked to work with, which holds the flyby sequence that the timeline shows.</param>
/// <param name="history">The undo history of the open level.</param>
/// <param name="deletion">Deletes objects.</param>
/// <param name="windows">Opens the windows of the objects.</param>
internal sealed class FlybyTimelineLevel(
    ICurrent<ILevelDocument> document,
    ICurrent<ISelectionService> selection,
    ICurrent<IPickService> picks,
    ICurrent<EditorUndoManager> history,
    ICurrent<ObjectDeletionCommands> deletion,
    ICurrent<ObjectWindows> windows)
{
    /// <summary>Gets the open level.</summary>
    public Level Level => document.Value.Level;

    /// <summary>Gets the undo history of the open level.</summary>
    public EditorUndoManager History => history.Value;

    /// <summary>Gets the first of the selected rooms.</summary>
    public Room SelectedRoom => selection.Value.Room;

    /// <summary>Gets the selected object, which is an <see cref="ObjectGroup"/> when there are several.</summary>
    public ObjectInstance? SelectedObject => selection.Value.Object;

    /// <summary>Selects one room.</summary>
    /// <param name="room">The room.</param>
    public void SelectRoom(Room room)
        => selection.Value.SelectRooms([room]);

    /// <summary>Selects an object.</summary>
    /// <param name="instance">The object, or <see langword="null"/> for none.</param>
    public void SelectObject(ObjectInstance? instance)
        => selection.Value.SelectObject(instance);

    /// <summary>Tells the other parts of the program which flyby sequence the timeline shows.</summary>
    /// <param name="sequence">The sequence, or <see langword="null"/> for none.</param>
    public void PickSequence(ushort? sequence)
        => picks.Value.SelectFlybySequence(sequence);

    /// <summary>Announces that a flyby camera was added or changed.</summary>
    /// <param name="camera">The camera.</param>
    /// <param name="change">What happened to it.</param>
    public void Announce(FlybyCameraInstance camera, ObjectChangeType change)
        => document.Value.AnnounceObjectChange(camera, change);

    /// <summary>Deletes cameras, which is no undo step: the timeline makes one of it, together with what it changes in the cameras that stay.</summary>
    /// <param name="cameras">The cameras.</param>
    /// <param name="owner">The window that owns the question; without one nothing is asked.</param>
    public void Delete(IReadOnlyCollection<FlybyCameraInstance> cameras, IWindowOwner? owner)
        => deletion.Value.Delete(cameras, owner, recordUndo: false);

    /// <summary>Opens the window of a camera.</summary>
    /// <param name="camera">The camera.</param>
    /// <param name="owner">The window that owns it.</param>
    public void Edit(FlybyCameraInstance camera, IWindowOwner? owner)
        => windows.Value.Edit(camera, owner);
}
