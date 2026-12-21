namespace TombEditor.Documents;

/// <summary>
/// A change of the level that leaves it with changes that were not saved: the message of a change notice, such as <see cref="RoomGeometryChangedMessage"/> or
/// <see cref="ObjectChangedMessage"/>. Only these messages can be announced by the level document (<see cref="ILevelDocument.Announce{TChange}"/>), which marks the level as
/// changed for each of them; a message about the document itself or about a service of the session, such as <see cref="UnsavedChangesChangedMessage"/>, is no change of the
/// level and does not implement it. The interface carries no members; the messenger still delivers each message to the recipients of its exact type.
/// </summary>
public interface ILevelChange;
