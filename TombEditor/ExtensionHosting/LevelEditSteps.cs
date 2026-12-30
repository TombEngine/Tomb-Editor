#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.Lighting;
using TombEditor.Notifications;
using TombEditor.Objects;
using TombEditor.Picks;
using TombEditor.Sessions;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Makes the changes of an edit that was checked, with the undo step and the notices that the same work by hand has. Each room is lit again once, after all the changes.
/// </summary>
/// <param name="session">The session of the level.</param>
/// <param name="document">The document of the level, which announces what changed.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="lighting">Lights the rooms of changed lights again.</param>
/// <param name="ids">Numbers the objects.</param>
/// <param name="picks">Holds the texture that the user paints with.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="rooms">Adds, moves, resizes, connects and deletes rooms.</param>
/// <param name="sectors">Makes the changes of sectors.</param>
/// <param name="triggers">Changes and adds triggers.</param>
/// <param name="ghostBlocks">Changes and adds ghost blocks.</param>
/// <param name="pieces">Places the pieces of levels.</param>
/// <param name="roomWork">Turns, merges and splits rooms.</param>
internal sealed class LevelEditSteps(
    LevelSession session,
    ILevelDocument document,
    EditorUndoManager history,
    ILevelLighting lighting,
    LevelIds ids,
    IPickService picks,
    INotificationService notifications,
    RoomEditSteps rooms,
    SectorChangeSteps sectors,
    TriggerEditSteps triggers,
    GhostBlockEditSteps ghostBlocks,
    PiecePlacement pieces,
    RoomWork roomWork)
{
    /// <summary>Makes the changes as one undo step, or none of them when one fails.</summary>
    /// <param name="title">The name of the step.</param>
    /// <param name="plan">The changes.</param>
    /// <param name="owner">What the edit is a part of, whose edits are one step as long as nothing else comes between them, or <see langword="null"/>.</param>
    /// <param name="author">The id of the extension that makes the edit, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the level changed.</returns>
    public bool Run(string title, LevelEditPlan plan, object? owner = null, string? author = null)
        => history.RunWhole(title, () =>
        {
            if (plan.Piece is { } piece)
            {
                pieces.Run(piece);
                return;
            }

            HashSet<Room> unlit = [];
            List<ObjectInstance> before = plan.RoomWork is not null || plan.Structure.LosesObjects || plan.Deletions.Count > 0 || plan.Triggers.Deletions.Count > 0 ? [.. session.Level.ExistingRooms.SelectMany(static room => room.AnyObjects)] : [];

            if (plan.RoomWork is { } work)
            {
                foreach ((int index, Room room) in roomWork.Run(work).Index())
                    plan.AddedRooms.Add(index, room);

                FindDeleted(before, plan);
                return;
            }

            // First, because its references follow what takes the place of a room or an object from here on.
            Change(plan.ExtensionParts);

            // Volumes can name the new event sets.
            Change(plan.EventSets);

            // The copies of rooms are made before anything else changes, and the places of objects are those in the moved rooms.
            IReadOnlySet<Room> unbuilt = rooms.Run(plan.Structure, plan.Copied);

            // The deleted objects go first, because the others can get their names and script ids.
            triggers.Detach(plan);
            Delete([.. GetDeletedTriggers(plan).Concat(plan.Deletions.Select(plan.Structure.GetCurrent)).Where(static instance => instance.Room is not null)], unlit);
            Change(plan.Changes, unlit);
            Rename(plan.Changes);
            Add(plan.Additions, unlit);
            ghostBlocks.Run(plan);
            triggers.Run(plan);
            Change(plan.Rooms, unlit);

            // What the edit takes out of a room is out of it now.
            rooms.Delete(plan.Structure);

            // A build lights its room with the lights that are there then, so it comes after them.
            unlit.ExceptWith(sectors.Run(plan.Sectors, plan.AddedFaces, plan.MissingFaces, unbuilt.Where(static room => room.ExistsInLevel).ToHashSet()));
            unlit.RemoveWhere(static room => !room.ExistsInLevel);

            if (unlit.Count > 0)
                lighting.UpdateRooms(unlit);

            FindDeleted(before, plan);
            Change(plan.Settings, plan.Notices);
        }, owner, author);

    private void Change(ExtensionParts? parts)
    {
        if (parts is null || parts == session.Level.ExtensionParts)
            return;

        history.Push(new ExtensionPartsUndoInstance(history));
        session.Level.ExtensionParts = parts;
        document.MarkChanged();
    }

    private void Change(EventSetsPlan? sets)
    {
        if (sets is null)
            return;

        EventSetsSnapshot before = EventSetsSnapshot.Capture(session.Level);
        EventSetsSnapshot after = sets.Apply(before);

        if (before.IsSameAs(after))
            return;

        List<VolumeInstance> volumes = after.Restore(session.Level);

        history.PushEventSetsChanged(before);
        volumes.ForEach(volume => document.AnnounceObjectChange(volume, ObjectChangeType.Change));
        document.AnnounceEventSetsChange();
    }

    // Last, because everything before was checked with the settings that the level has. The same settings are no change of the level.
    private void Change(LevelSettings? settings, List<EditNotice> notices)
    {
        if (settings is null || LevelSettingsSnapshot.Capture(session.Level, settings).IsSameAs(settings))
            return;

        // A texture that goes cannot be painted with.
        if (picks.Texture.Texture is LevelTexture picked && session.Level.Settings.Textures.Contains(picked) && !settings.Textures.Exists(texture => texture.UniqueID == picked.UniqueID))
            picks.SelectTexture(TextureArea.None);

        history.UpdateLevelSettingsWithUndo(settings);
        notices.ForEach(notice => notifications.NotifyOrClear(notice.Text, notice.Type));
    }

    // A copy that took the place of an object that was cut has its id.
    private void FindDeleted(List<ObjectInstance> before, LevelEditPlan plan)
    {
        if (before.Count == 0)
            return;

        HashSet<ObjectId> left = [.. session.Level.ExistingRooms.SelectMany(static room => room.AnyObjects).Select(ids.GetId)];

        plan.Copied.RemoveAll(copy => !left.Contains(copy.Copy));
        left.UnionWith(plan.Deletions.Concat(plan.Structure.NamedPortals).Concat(GetDeletedTriggers(plan)).Select(ids.GetId));
        plan.AlsoDeleted.AddRange(before.Select(ids.GetId).Distinct().Where(id => !left.Contains(id)));
    }

    // One that lost all its sectors is in no room any more.
    private static IEnumerable<ObjectInstance> GetDeletedTriggers(LevelEditPlan plan)
        => plan.Triggers.Deletions.Select(plan.Structure.GetCurrent);

    private void Delete(List<ObjectInstance> objects, HashSet<Room> unlit)
    {
        if (objects.Count == 0)
            return;

        var removal = new ObjectRemoval(document, room => unlit.Add(room), history.RebuildRoom);

        ObjectsDeletionStep.Capture(history, objects).Push();

        foreach (ObjectInstance instance in objects)
            removal.Remove(instance);
    }

    private void Change(List<ObjectChangePlan> changes, HashSet<Room> unlit)
    {
        List<EditorUndoRedoInstance> steps = [];
        List<ObjectInstance> changed = [];

        foreach (ObjectChangePlan change in changes)
        {
            Room room = change.Instance.Room;
            EditorUndoRedoInstance[] before = [history.CreateObjectTransformed(change.Instance), new ChangeObjectPropertyUndoInstance(history, change.Instance), .. GetOwnSteps(change.Instance)];

            try
            {
                Write(change);
            }
            catch
            {
                // The objects before this one have no step yet, and without one nothing takes them back.
                history.Push(new EditorUndoRedoBatch(history, [.. steps, .. before]));
                throw;
            }

            EditorUndoRedoInstance[] real = [.. before.Where(static step => step.HasChanged())];

            if (real.Length == 0)
                continue;

            steps.AddRange(real);
            changed.Add(change.Instance);

            if (change.Instance is LightInstance)
                unlit.UnionWith([room, change.Instance.Room]);
        }

        if (steps.Count == 0)
            return;

        history.Push(new EditorUndoRedoBatch(history, steps));
        document.AnnounceObjectChange(changed, ObjectChangeType.Change);
    }

    // What the step of the properties does not hold, because the editor changes it in panels and windows of their own.
    private ObjectStateUndoInstance[] GetOwnSteps(PositionBasedObjectInstance instance) => instance switch
    {
        ItemInstance item => [new ObjectStateUndoInstance(history, item, ObjectStateCaptures.LuaProperties(item))],
        VolumeInstance volume => [new ObjectStateUndoInstance(history, volume, ObjectStateCaptures.Volume(volume))],
        _ => []
    };

    private void Write(ObjectChangePlan change)
    {
        PositionBasedObjectInstance instance = change.Instance;

        // Before the object changes rooms, because the place in the level is a sum that can round differently in another one.
        bool isMoved = change.Position is not null && change.Position != instance.WorldPosition;

        if (change.Room is { } room && room != instance.Room)
            room.MoveObjectFrom(session.Level, instance.Room, instance);

        if (isMoved && change.Position is { } position)
            instance.Position = position - instance.Room.WorldPos;

        ObjectValues.Write(change.Values, instance, session.Level.Settings);

        // The place of a selected group is that of its root.
        if (history.Selection.Object is ObjectGroup group && group.RootObject == instance)
            group.SetRoom(instance.Room).SetOrigin(instance.Position);
    }

    private void Rename(List<ObjectChangePlan> changes)
    {
        List<PositionAndScriptBasedObjectInstance> objects = [];
        List<string?> names = [];
        List<string?> previous = [];

        foreach (ObjectChangePlan change in changes)
        {
            if (change.Values.LuaName is not { } name || change.Instance is not PositionAndScriptBasedObjectInstance named)
                continue;

            objects.Add(named);
            names.Add(name);
            previous.Add(named.LuaName);
            named.LuaName = name;
        }

        if (objects.Count == 0)
            return;

        history.Push(new LuaNamesUndoInstance(history, objects, names, previous));
        document.AnnounceObjectChange(objects, ObjectChangeType.Change);
    }

    private void Add(List<ObjectAdditionPlan> additions, HashSet<Room> unlit)
    {
        if (additions.Count == 0)
            return;

        // The names that later additions bring along are taken too.
        HashSet<string> takenNames = [.. session.Level.GetAllLuaNames(), .. additions.Select(static addition => addition.Values.LuaName).OfType<string>()];

        foreach (ObjectAdditionPlan addition in additions)
        {
            PositionBasedObjectInstance instance = addition.Instance;

            instance.Position = addition.Position - addition.Room.WorldPos;
            ObjectValues.Write(addition.Values, instance, session.Level.Settings);

            if (addition.Values.LuaName is { } name && instance is PositionAndScriptBasedObjectInstance named)
                named.LuaName = name;

            addition.Room.AddObject(session.Level, instance);
            history.PushObjectCreated(instance);
            NewObjectIds.Give(session.Level, [instance], takenNames);
            document.AnnounceObjectChange(instance, ObjectChangeType.Add);

            if (instance is LightInstance)
                unlit.Add(addition.Room);
        }
    }

    private void Change(List<RoomChangePlan> rooms, HashSet<Room> unlit)
    {
        List<UndoRedoInstance> steps = [];
        List<Room> changed = [];

        foreach (RoomChangePlan change in rooms)
        {
            if (change.IsEmpty)
                continue;

            changed.Add(change.Room);

            if (change.Name is { } name)
            {
                steps.Add(new RoomNameUndoInstance(history, change.Room));
                change.Room.Name = name;
            }

            if (change.Tags is not null || change.IsLocked is not null || change.Settings is not null)
                steps.Add(new RoomPropertyUndoInstance(history, change.Room));

            if (change.Tags is { } tags)
                change.Room.Properties.Tags = tags;

            if (change.IsLocked is { } isLocked)
                change.Room.Properties.Locked = isLocked;

            if (change.Settings is { } settings)
            {
                if (settings.AmbientLight is { } light && light != change.Room.Properties.AmbientLight)
                    unlit.Add(change.Room);

                RoomSettingValues.Write(settings, change.Room.Properties);
            }

            if (change.FlipMap is { } flipMap)
            {
                Room other = change.Room.AlternateOpposite;

                steps.Add(new AlternateGroupUndoInstance(history, change.Room, other));
                change.Room.AlternateGroup = other.AlternateGroup = flipMap;
                changed.Add(other);
            }
        }

        if (changed.Count == 0)
            return;

        history.Push(steps);

        foreach (Room room in changed)
            document.AnnounceRoomPropertiesChange(room);

        if (rooms.Any(static change => change.Name is not null))
            document.AnnounceRoomListChange();
    }
}
