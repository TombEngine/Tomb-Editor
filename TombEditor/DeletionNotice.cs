#nullable enable

using NLog;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Notifications;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor;

/// <summary>
/// Tells the user that a delete also removes triggers that point at what is deleted (as their target, timer or extra). A delete that asks
/// for a confirmation adds the count to its question; a delete that does not ask logs the count and shows it as an information message.
/// </summary>
internal static class DeletionNotice
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>
    /// Counts the triggers that deleting the selected objects removes besides the selected triggers: the ones that point at an object of the
    /// selection (a group counts its members).
    /// </summary>
    public static int CountForObjects(Level level, IEnumerable<ObjectInstance> selection)
        => Count(level, selection, []);

    /// <summary>
    /// Counts the triggers in other rooms that deleting the rooms removes: the ones that point at one of the rooms or at an object in them.
    /// The triggers of the deleted rooms go with the rooms and are not counted.
    /// </summary>
    public static int CountForRooms(Level level, IReadOnlyCollection<Room> rooms)
        => Count(level, [], rooms);

    /// <summary>
    /// Counts the triggers that deleting the selected objects and the rooms removes, leaving out the selected triggers and the triggers inside
    /// the deleted rooms (they are deleted anyway).
    /// </summary>
    public static int Count(Level level, IEnumerable<ObjectInstance> selection, IReadOnlyCollection<Room> deletedRooms)
    {
        var objects = new List<ObjectInstance>();
        var selectedTriggers = new HashSet<TriggerInstance>(ReferenceEqualityComparer.Instance);

        foreach (var instance in selection)
        {
            switch (instance)
            {
                case ObjectGroup group:
                    objects.AddRange(group);
                    break;

                case TriggerInstance trigger:
                    selectedTriggers.Add(trigger);
                    break;

                default:
                    objects.Add(instance);
                    break;
            }
        }

        foreach (var room in deletedRooms)
            objects.AddRange(room.AnyObjects);

        return level.FindTriggersPointingAt(objects, deletedRooms)
            .Count(trigger => trigger.Room is not null && !selectedTriggers.Contains(trigger) && !deletedRooms.Contains(trigger.Room));
    }

    /// <summary>
    /// Counts the objects of a selection that a trigger can point at, a group counting its members: the number that tells whether a notice
    /// speaks of "it" or "them". Selected triggers and portals are not counted.
    /// </summary>
    public static int CountPointable(IEnumerable<ObjectInstance> selection)
        => selection.Sum(instance => instance is ObjectGroup group ? group.Count(Level.IsTriggerTarget) : Level.IsTriggerTarget(instance) ? 1 : 0);

    /// <summary>
    /// The question of the delete of every object of the rooms ("Delete objects in selected rooms"). The command deletes no room, so the count
    /// includes the triggers of the same rooms that point at a deleted object.
    /// </summary>
    public static string DeleteAllObjectsQuestion(Level level, IEnumerable<Room> rooms)
    {
        var objects = rooms.SelectMany(room => room.Objects.Where(instance => instance is not LightInstance)).Cast<ObjectInstance>().ToList();

        return WithNotice("Do you want to delete all objects in selected rooms?",
            CountForObjects(level, objects), inOtherRooms: false, CountPointable(objects));
    }

    /// <summary>
    /// The question of the delete of every object that has no wad entry ("Delete missing objects").
    /// </summary>
    public static string DeleteMissingObjectsQuestion(Level level, IEnumerable<ObjectInstance> missing)
    {
        var objects = missing.ToList();

        const string question = "Do you want to delete all missing objects in all rooms?\nThis will also remove associated triggers.";

        return WithNotice(question, CountForObjects(level, objects), inOtherRooms: false, CountPointable(objects));
    }

    /// <summary>
    /// The question of the delete of the flip room of a room.
    /// </summary>
    public static string FlipRoomQuestion(Level level, Room room)
    {
        int pointingTriggers = room.AlternateRoom is null ? 0 : CountForRooms(level, [room.AlternateRoom]);

        return WithNotice("Do you really want to delete the flip room?", pointingTriggers, inOtherRooms: true);
    }

    /// <summary>
    /// The sentence that a confirmation adds: "This also removes 2 triggers in other rooms that point at it." Empty for no trigger.
    /// </summary>
    /// <param name="count">The number of triggers.</param>
    /// <param name="inOtherRooms">Whether the triggers are known to be in other rooms (a room delete) or can be anywhere (an object delete).</param>
    /// <param name="deleted">The number of objects or rooms that are deleted; several make "them" of "it".</param>
    public static string DescribeAhead(int count, bool inOtherRooms, int deleted = 1)
    {
        if (count <= 0)
            return string.Empty;

        return $"This also removes {Triggers(count, inOtherRooms)} that {(count == 1 ? "points" : "point")} at {Pronoun(deleted)}.";
    }

    /// <summary>
    /// The sentence that a delete without a question shows afterwards. Empty for no trigger.
    /// </summary>
    /// <param name="count">The number of triggers.</param>
    /// <param name="inOtherRooms">Whether the triggers are known to be in other rooms (a room delete) or can be anywhere (an object delete).</param>
    /// <param name="deleted">The number of objects or rooms that are deleted; several make "them" of "it".</param>
    public static string DescribeDone(int count, bool inOtherRooms, int deleted = 1)
        => count <= 0 ? string.Empty : $"The delete also removed {Triggers(count, inOtherRooms)} that pointed at {Pronoun(deleted)}.";

    /// <summary>
    /// The question of a confirmation with the count added on a new line, or the question as it is for no trigger.
    /// </summary>
    /// <param name="question">The question that the delete asks.</param>
    /// <param name="count">The number of triggers.</param>
    /// <param name="inOtherRooms">Whether the triggers are known to be in other rooms (a room delete) or can be anywhere (an object delete).</param>
    /// <param name="deleted">The number of objects or rooms that are deleted.</param>
    public static string WithNotice(string question, int count, bool inOtherRooms, int deleted = 1)
        => count <= 0 ? question : question + "\n" + DescribeAhead(count, inOtherRooms, deleted);

    /// <summary>
    /// Logs the count and shows it as a notification, for a delete that did not ask. Does nothing for no trigger.
    /// </summary>
    public static void Report(INotificationService notifications, int count, bool inOtherRooms, int deleted = 1)
    {
        if (count <= 0)
            return;

        string message = DescribeDone(count, inOtherRooms, deleted);

        s_logger.Info(message);
        notifications.NotifyOrClear(message, PopupType.Info);
    }

    /// <summary>
    /// Logs the count and shows it through the message area of the editor, for a delete that did not ask. Does nothing for no trigger.
    /// </summary>
    public static void Report(Editor editor, int count, bool inOtherRooms, int deleted = 1)
    {
        if (count <= 0)
            return;

        string message = DescribeDone(count, inOtherRooms, deleted);

        s_logger.Info(message);
        editor.SendMessage(message, PopupType.Info);
    }

    private static string Pronoun(int deleted)
        => deleted > 1 ? "them" : "it";

    private static string Triggers(int count, bool inOtherRooms)
    {
        if (!inOtherRooms)
            return count == 1 ? "1 trigger" : $"{count} triggers";

        return count == 1 ? "1 trigger in another room" : $"{count} triggers in other rooms";
    }
}
