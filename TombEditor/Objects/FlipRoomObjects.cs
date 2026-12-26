#nullable enable

using System.Linq;
using TombEditor.Commands;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Objects;

/// <summary>
/// The objects that a flip room takes. The engines keep the moveables of the base room when a room flips, so a moveable in the flip room would never
/// be in the game.
/// </summary>
internal static class FlipRoomObjects
{
    /// <summary>What the user and the agent read when a flip room does not take an object.</summary>
    public const string Refusal = "You can't add moveables to a flipped room.";

    /// <summary>Gets whether a room takes an object, or every object of a group.</summary>
    /// <param name="room">The room.</param>
    /// <param name="instance">The object, or a group.</param>
    public static bool Takes(Room room, ObjectInstance instance)
        => !room.IsAlternate || !(instance is ObjectGroup group ? group.Any(IsMoveable) : IsMoveable(instance));

    /// <summary>Refuses an object that the room does not take.</summary>
    /// <param name="room">The room.</param>
    /// <param name="instance">The object, or a group.</param>
    /// <exception cref="CommandRefusedException">The room is a flip room and the object is or holds a moveable.</exception>
    public static void Require(Room room, ObjectInstance instance)
    {
        if (!Takes(room, instance))
            throw new CommandRefusedException(Refusal, PopupType.Info);
    }

    private static bool IsMoveable(ObjectInstance instance)
        => instance is ItemInstance item && !item.ItemType.IsStatic;
}
