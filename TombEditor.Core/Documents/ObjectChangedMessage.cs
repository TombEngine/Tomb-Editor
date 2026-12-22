using TombLib.LevelData;

namespace TombEditor.Documents;

/// <summary>
/// Sent by the level document of the current level session (<see cref="ILevelDocument.Announce{TChange}"/>) after an object of the level was added, removed or changed: a moveable,
/// a static, a light, a trigger, a portal, a volume or any other object instance. An object
/// group is announced as one message for each of its objects.
/// </summary>
/// <param name="Room">The room of the object; for a removed object, the room that it was removed from.</param>
/// <param name="Object">The object.</param>
/// <param name="ChangeType">What happened to the object.</param>
public sealed record ObjectChangedMessage(Room Room, ObjectInstance Object, ObjectChangeType ChangeType) : ILevelChange;
