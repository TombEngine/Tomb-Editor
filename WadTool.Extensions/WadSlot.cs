namespace WadTool.Extensions;

/// <summary>
/// Names a slot of a wad.
/// </summary>
/// <param name="Kind">The kind of the object that the slot is for.</param>
/// <param name="Number">The number of the slot among those of the kind.</param>
public readonly record struct WadSlot(WadObjectKind Kind, uint Number);

/// <summary>
/// The kinds of objects in a wad.
/// </summary>
public enum WadObjectKind
{
    /// <summary>An object with bones and animations.</summary>
    Moveable,

    /// <summary>A static mesh.</summary>
    Static,

    /// <summary>A sequence of sprites.</summary>
    SpriteSequence
}
