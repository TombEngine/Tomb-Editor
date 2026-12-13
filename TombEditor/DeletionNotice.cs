#nullable enable

using NLog;
using System.Collections.Generic;
using System.Linq;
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

        if (objects.Count == 0)
            return 0;

        return level.FindTriggersPointingAt(objects, []).Count(trigger => !selectedTriggers.Contains(trigger));
    }

    /// <summary>
    /// Counts the triggers in other rooms that deleting the rooms removes: the ones that point at one of the rooms or at an object in them.
    /// The triggers of the deleted rooms go with the rooms and are not counted.
    /// </summary>
    public static int CountForRooms(Level level, HashSet<Room> rooms)
        => level.FindTriggersPointingAt(rooms.SelectMany(room => room.AnyObjects), rooms)
            .Count(trigger => trigger.Room is not null && !rooms.Contains(trigger.Room));

    /// <summary>
    /// The sentence that a confirmation adds: "This also removes 2 triggers in other rooms that point at it." Empty for no trigger.
    /// </summary>
    /// <param name="count">The number of triggers.</param>
    /// <param name="inOtherRooms">Whether the triggers are known to be in other rooms (a room delete) or can be anywhere (an object delete).</param>
    public static string DescribeAhead(int count, bool inOtherRooms)
        => count <= 0 ? string.Empty : $"This also removes {Triggers(count, inOtherRooms)} that {(count == 1 ? "points" : "point")} at it.";

    /// <summary>
    /// The sentence that a delete without a question shows afterwards. Empty for no trigger.
    /// </summary>
    /// <param name="count">The number of triggers.</param>
    /// <param name="inOtherRooms">Whether the triggers are known to be in other rooms (a room delete) or can be anywhere (an object delete).</param>
    public static string DescribeDone(int count, bool inOtherRooms)
        => count <= 0 ? string.Empty : $"The delete also removed {Triggers(count, inOtherRooms)} that pointed at it.";

    /// <summary>
    /// Logs the count and shows it through the message area of the editor, for a delete that did not ask. Does nothing for no trigger.
    /// </summary>
    public static void Report(Editor editor, int count, bool inOtherRooms)
    {
        if (count <= 0)
            return;

        string message = DescribeDone(count, inOtherRooms);

        s_logger.Info(message);
        editor.SendMessage(message, PopupType.Info);
    }

    private static string Triggers(int count, bool inOtherRooms)
    {
        if (!inOtherRooms)
            return count == 1 ? "1 trigger" : $"{count} triggers";

        return count == 1 ? "1 trigger in another room" : $"{count} triggers in other rooms";
    }
}
