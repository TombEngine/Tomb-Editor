#nullable enable

using Nickelony.Toolkit.MessageBox;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Objects;
using TombEditor.Selection;
using TombEditor.Settings;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.WPF;

namespace TombEditor.Commands.Objects;

/// <summary>The bodies of the interactive commands that delete objects, with the questions that they ask first.</summary>
internal static class ObjectDeletionCommands
{
    /// <summary>Deletes every selected object in one undo step, or, in the 2D map with no object selected, the selected rooms, each after its confirmation.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void Delete(CommandArgs args)
    {
        if (DeleteCommandTarget.IsSelectedObject(args.Editor.Mode, args.Editor.SelectedObject, args.Editor.SelectedRoom))
        {
            Delete(args.Editor, args.Editor.Service<ISelectionService>().Objects, args.Window);
            return;
        }

        if (args.Editor.Mode == EditorMode.Map2D)
            RoomInteractiveCommands.Delete(args.Editor, args.Editor.SelectedRooms, args.Window);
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
    {
        if (objects.Count == 0)
            return;

        bool asks = owner is not null
            && (editor.Settings.Get(InterfaceSettings.WarnBeforeDeletingObjects) || objects.Any(static instance => instance is TriggerInstance or PortalInstance));

        if (asks)
        {
            string target = objects.Count > 1 || objects.First() is ObjectGroup ? "specified objects" : objects.First().ToString() ?? string.Empty;
            string question = DeletionNotice.WithNotice($"Do you really want to delete {target}?", DeletionNotice.CountForObjects(editor.Level, objects), inOtherRooms: false, DeletionNotice.CountPointable(objects));

            if (UserDialogs.Show(owner, question, "Confirm delete", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != MessageBoxOutcome.Yes)
                return;
        }

        editor.Service<ObjectDeletion>().Delete(objects, recordUndo, announceTriggers: !asks);
    }

    /// <summary>Deletes, after a question, the objects of the level whose wad object or model is missing.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void DeleteMissing(CommandArgs args)
    {
        var missing = args.Editor.Level.ExistingRooms.SelectMany(room => MissingObjects.Of(args.Editor.Level, room)).ToList();

        if (UserDialogs.Show(args.Window, DeletionNotice.DeleteMissingObjectsQuestion(args.Editor.Level, missing),
                               "Delete all missing objects", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes)
        {
            DeleteInOneStep(args.Editor, missing);
        }
    }

    /// <summary>Deletes, after a question, the positioned objects but the lights of the selected rooms.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void DeleteAllObjects(CommandArgs args)
    {
        // The command deletes no room, so the triggers of the selected rooms that point at a deleted object go too, and the question says so.
        if (UserDialogs.Show(args.Window, DeletionNotice.DeleteAllObjectsQuestion(args.Editor.Level, args.Editor.SelectedRooms),
                               "Delete all objects", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes)
        {
            DeleteInOneStep(args.Editor, args.Editor.SelectedRooms.SelectMany(room => room.Objects).Where(instance => instance is not LightInstance));
        }
    }

    /// <summary>Deletes, after a question, the triggers of the selected rooms.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void DeleteAllTriggers(CommandArgs args)
    {
        if (UserDialogs.Show(args.Window, "Do you want to delete all triggers in selected rooms?",
                               "Delete all triggers", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes)
        {
            DeleteInOneStep(args.Editor, args.Editor.SelectedRooms.SelectMany(room => room.Triggers));
        }
    }

    /// <summary>Deletes, after a question, the lights of the selected rooms.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void DeleteAllLights(CommandArgs args)
    {
        if (UserDialogs.Show(args.Window, "Do you want to delete all lights in selected rooms?",
                               "Delete all lights", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes)
        {
            DeleteInOneStep(args.Editor, args.Editor.SelectedRooms.SelectMany(room => room.Objects).Where(instance => instance is LightInstance));
        }
    }

    /// <summary>Deletes objects and triggers, with the triggers that point at them, as one undo step; without an object nothing happens. It asks nothing.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="objects">The objects and triggers.</param>
    public static void DeleteInOneStep(Editor editor, IEnumerable<ObjectInstance> objects)
    {
        if (ObjectsDeletionUndoInstance.Capture(editor.UndoManager, objects) is not { } deletion)
            return;

        editor.UndoManager.Push(deletion);
        deletion.Delete();
    }
}
