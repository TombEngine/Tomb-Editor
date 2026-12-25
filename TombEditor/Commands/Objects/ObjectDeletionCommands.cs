#nullable enable

using Nickelony.Toolkit.MessageBox;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Modes;
using TombEditor.Objects;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Workbench.Settings;
using TombLib.WPF;

namespace TombEditor.Commands.Objects;

/// <summary>The bodies of the interactive commands that delete objects, with the questions that they ask first.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="modes">The mode, the tool and the action of the editor.</param>
/// <param name="settings">The settings of the editor.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="deletion">Deletes objects.</param>
/// <param name="rooms">Deletes the selected rooms after a question.</param>
internal sealed class ObjectDeletionCommands(
    LevelSession session,
    ISelectionService selection,
    IModeService modes,
    ISettings settings,
    EditorUndoManager history,
    ObjectDeletion deletion,
    RoomStructureCommands rooms)
{
    /// <summary>Deletes every selected object in one undo step, or, in the 2D map with no object selected, the selected rooms, each after its confirmation.</summary>
    /// <param name="owner">The window that asks.</param>
    public void Delete(IWindowOwner? owner)
    {
        if (DeleteCommandTarget.IsSelectedObject(modes.Mode, selection.Object, selection.Room))
        {
            Delete(selection.Objects, owner);
            return;
        }

        if (modes.Mode == EditorMode.Map2D)
            rooms.Delete(selection.Rooms, owner);
    }

    /// <summary>
    /// Deletes objects with the triggers that point at them. The user is asked first when the settings say so and always about a trigger or a portal; without a question the number of the triggers
    /// that went is told afterwards.
    /// </summary>
    /// <param name="objects">The objects. A group stands for its members.</param>
    /// <param name="owner">The window that owns the question; without one nothing is asked.</param>
    /// <param name="recordUndo">Whether the deletion is an undo step; a caller that records it itself passes <see langword="false"/>.</param>
    public void Delete(IReadOnlyCollection<ObjectInstance> objects, IWindowOwner? owner, bool recordUndo = true)
    {
        if (objects.Count == 0)
            return;

        bool asks = owner is not null
            && (settings.Get(InterfaceSettings.WarnBeforeDeletingObjects) || objects.Any(static instance => instance is TriggerInstance or PortalInstance));

        if (asks)
        {
            string target = objects.Count > 1 || objects.First() is ObjectGroup ? "specified objects" : objects.First().ToString() ?? string.Empty;
            string question = DeletionNotice.WithNotice($"Do you really want to delete {target}?", DeletionNotice.CountForObjects(session.Level, objects), inOtherRooms: false, DeletionNotice.CountPointable(objects));

            if (UserDialogs.Show(owner, question, "Confirm delete", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != MessageBoxOutcome.Yes)
                return;
        }

        deletion.Delete(objects, recordUndo, announceTriggers: !asks);
    }

    /// <summary>Deletes, after a question, the objects of the level whose wad object or model is missing.</summary>
    /// <param name="owner">The window that asks.</param>
    public void DeleteMissing(IWindowOwner? owner)
    {
        var missing = session.Level.ExistingRooms.SelectMany(room => MissingObjects.Of(session.Level, room)).ToList();

        if (UserDialogs.Show(owner, DeletionNotice.DeleteMissingObjectsQuestion(session.Level, missing),
                               "Delete all missing objects", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes)
        {
            DeleteInOneStep(missing);
        }
    }

    /// <summary>Deletes, after a question, the positioned objects but the lights of the selected rooms.</summary>
    /// <param name="owner">The window that asks.</param>
    public void DeleteAllObjects(IWindowOwner? owner)
    {
        // The command deletes no room, so the triggers of the selected rooms that point at a deleted object go too, and the question says so.
        if (UserDialogs.Show(owner, DeletionNotice.DeleteAllObjectsQuestion(session.Level, selection.Rooms),
                               "Delete all objects", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes)
        {
            DeleteInOneStep(selection.Rooms.SelectMany(room => room.Objects).Where(instance => instance is not LightInstance));
        }
    }

    /// <summary>Deletes, after a question, the triggers of the selected rooms.</summary>
    /// <param name="owner">The window that asks.</param>
    public void DeleteAllTriggers(IWindowOwner? owner)
    {
        if (UserDialogs.Show(owner, "Do you want to delete all triggers in selected rooms?",
                               "Delete all triggers", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes)
        {
            DeleteInOneStep(selection.Rooms.SelectMany(room => room.Triggers));
        }
    }

    /// <summary>Deletes, after a question, the lights of the selected rooms.</summary>
    /// <param name="owner">The window that asks.</param>
    public void DeleteAllLights(IWindowOwner? owner)
    {
        if (UserDialogs.Show(owner, "Do you want to delete all lights in selected rooms?",
                               "Delete all lights", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes)
        {
            DeleteInOneStep(selection.Rooms.SelectMany(room => room.Objects).Where(instance => instance is LightInstance));
        }
    }

    /// <summary>Deletes objects and triggers, with the triggers that point at them, as one undo step; without an object nothing happens. It asks nothing.</summary>
    /// <param name="objects">The objects and triggers.</param>
    public void DeleteInOneStep(IEnumerable<ObjectInstance> objects)
    {
        if (ObjectsDeletionUndoInstance.Capture(history, objects) is not { } step)
            return;

        history.Push(step);
        step.Delete();
    }

    /// <summary>
    /// Deletes objects with the triggers that point at them. The user is asked first when the settings say so and always about a trigger or a portal; without a question the number of the triggers
    /// that went is told afterwards.
    /// </summary>
    /// <param name="editor">The editor.</param>
    /// <param name="objects">The objects. A group stands for its members.</param>
    /// <param name="owner">The window that owns the question; without one nothing is asked.</param>
    /// <param name="recordUndo">Whether the deletion is an undo step; a caller that records it itself passes <see langword="false"/>.</param>
    public static void Delete(Editor editor, IReadOnlyCollection<ObjectInstance> objects, IWindowOwner? owner, bool recordUndo = true)
        => For(editor).Delete(objects, owner, recordUndo);

    /// <summary>Deletes objects and triggers, with the triggers that point at them, as one undo step; without an object nothing happens. It asks nothing.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="objects">The objects and triggers.</param>
    public static void DeleteInOneStep(Editor editor, IEnumerable<ObjectInstance> objects)
        => For(editor).DeleteInOneStep(objects);

    // For the callers that still have the editor and not the services of the session.
    private static ObjectDeletionCommands For(Editor editor)
        => editor.Service<ObjectDeletionCommands>();
}
