namespace TombEditor;

/// <summary>
/// What happened to an object of the level, as a change notice tells it.
/// </summary>
public enum ObjectChangeType
{
    /// <summary>The object was added to a room.</summary>
    Add,

    /// <summary>The object was removed from its room.</summary>
    Remove,

    /// <summary>A property of the object, its position included, changed.</summary>
    Change
}
