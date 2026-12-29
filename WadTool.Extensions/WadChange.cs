using System.Collections.Generic;
using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// One change of a wad. A later version can add some.
/// </summary>
public abstract record WadChange
{
    private protected WadChange()
    { }
}

/// <summary>
/// Deletes an object.
/// </summary>
/// <param name="Slot">The slot of the object.</param>
public sealed record DeleteObject(WadSlot Slot) : WadChange;

/// <summary>
/// Moves an object to another slot.
/// </summary>
/// <param name="From">The slot of the object.</param>
/// <param name="To">The new slot, which is of the same kind. No other object may be in it after the edit.</param>
public sealed record MoveObject(WadSlot From, WadSlot To) : WadChange;

/// <summary>
/// Copies objects into the wad, as the copy of the main window does it: a moveable that comes from a wad for another engine is converted.
/// </summary>
/// <param name="From">The wad to copy from, which can be the destination wad itself.</param>
/// <param name="Copies">The objects. One change for all of them is much faster than one for each when they have to be converted.</param>
public sealed record CopyObjects(WadPlace From, IReadOnlyList<WadCopy> Copies) : WadChange
{
    /// <summary>Gets whether a copy replaces the object that is in its slot. Without it, the edit is refused when a slot is occupied.</summary>
    public bool Replace { get; init; }

    /// <summary>Gets whether the Lara of an older engine is replaced by the Lara that comes with WadTool when she is copied into a wad for TombEngine. Without it, she is converted.</summary>
    public bool UseShippedLara { get; init; }
}

/// <summary>
/// An object to copy.
/// </summary>
/// <param name="From">The slot of the object.</param>
/// <param name="To">
/// The slot for the copy, or <see langword="null"/> for the slot that belongs to the object in the engine of the destination. The edit is refused when that engine has none or several for it.
/// </param>
public readonly record struct WadCopy(WadSlot From, WadSlot? To = null);

/// <summary>
/// Sets how the meshes of an object are lit. A sprite sequence has none, so nothing happens to it.
/// </summary>
/// <param name="Slot">The slot of the object.</param>
/// <param name="Lighting">The lighting.</param>
public sealed record SetLighting(WadSlot Slot, WadLighting Lighting) : WadChange;

/// <summary>
/// Gives a static other values, or makes a new one in an empty slot. What is not set stays as it is, such as the lights of the static.
/// </summary>
/// <param name="Slot">The slot of the static.</param>
public sealed record SetStatic(WadSlot Slot) : WadChange
{
    /// <summary>Gets the new mesh, which <see cref="IWadModels.ReadAsync"/> has read for a wad of the same engine. It can go into several slots. A new static needs one.</summary>
    public IWadMesh? Mesh { get; init; }

    /// <summary>Gets whether the box to collide with and the box to see the static by stay as they are when it gets a mesh. Without it, both get the size of the mesh. A new static has none to keep.</summary>
    public bool KeepBoxes { get; init; }
}

/// <summary>
/// Changes what the extension keeps in the file of the wad, which <see cref="IOwnWadData"/> reads. An edit can do it once.
/// </summary>
/// <param name="Data">The data, which replaces what was there, or <see langword="null"/> to keep nothing any more.</param>
public sealed record SetOwnData(ExtensionData? Data) : WadChange;
