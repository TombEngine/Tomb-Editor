using System;
using System.Collections.Generic;
using TombLib.Extensions;

namespace WadTool.Extensions;

/// <summary>
/// What a change can do with the destination wad. Each call works on what the calls before it left. It is valid until the change returns.
/// </summary>
public interface IWadEdit
{
    /// <summary>
    /// Removes an object.
    /// </summary>
    /// <param name="slot">The slot of the object.</param>
    /// <exception cref="ArgumentException">The slot is empty.</exception>
    void Delete(WadSlot slot);

    /// <summary>
    /// Moves an object to another slot.
    /// </summary>
    /// <param name="from">The slot of the object.</param>
    /// <param name="to">The new slot, which is empty and of the same kind.</param>
    /// <exception cref="ArgumentException">The first slot is empty, or the second one is not empty or of another kind.</exception>
    void Move(WadSlot from, WadSlot to);

    /// <summary>
    /// Copies objects into the wad, as the copy of the main window does it: a moveable that comes from a wad for another engine is converted.
    /// </summary>
    /// <param name="from">The wad to copy from, which can be the destination wad itself.</param>
    /// <param name="copies">The objects. One call for all of them is much faster than one for each when they have to be converted.</param>
    /// <param name="options">What the main window would ask the user, or <see langword="null"/> for the defaults.</param>
    /// <returns>The slots of the copies, in the order of <paramref name="copies"/>.</returns>
    /// <exception cref="ArgumentException">
    /// A slot to copy from is empty, a slot to copy to is of another kind, occupied or named twice, or the engine of the destination has no slot or several slots for an object and the copy
    /// names none.
    /// </exception>
    /// <exception cref="InvalidOperationException">No wad is open in the place to copy from.</exception>
    IReadOnlyList<WadSlot> Copy(WadPlace from, IReadOnlyList<WadCopy> copies, WadCopyOptions? options = null);

    /// <summary>
    /// Sets how the meshes of an object are lit.
    /// </summary>
    /// <param name="slot">The slot of the object. A sprite sequence has no meshes, so nothing happens to it.</param>
    /// <param name="lighting">The lighting.</param>
    /// <exception cref="ArgumentException">The slot is empty.</exception>
    void SetLighting(WadSlot slot, WadLighting lighting);

    /// <summary>
    /// Gives a static a mesh from a file, and sets its two boxes to the size of the mesh. An empty slot gets a new static; one that is there keeps the rest, such as its lights.
    /// </summary>
    /// <param name="slot">The slot of the static.</param>
    /// <param name="mesh">The mesh, which <see cref="IWadModels.ReadAsync"/> has read. It can go into several slots.</param>
    /// <exception cref="ArgumentException">The slot is not for a static, or the mesh is not one that WadTool has read.</exception>
    /// <exception cref="InvalidOperationException">The mesh was read for a wad of an engine with other textures. Read it again.</exception>
    void SetMesh(WadSlot slot, IWadMesh mesh);

    /// <summary>
    /// Changes what the extension keeps in the file of the wad, which <see cref="IOwnWadData"/> reads.
    /// </summary>
    /// <param name="data">The data, which replaces what was there, or <see langword="null"/> to keep nothing any more.</param>
    void SetOwnData(ExtensionData? data);
}

/// <summary>
/// An object to copy.
/// </summary>
/// <param name="From">The slot of the object.</param>
/// <param name="To">The slot for the copy, or <see langword="null"/> for the slot that belongs to the object in the engine of the destination.</param>
public readonly record struct WadCopy(WadSlot From, WadSlot? To = null);

/// <summary>
/// What the main window would ask the user about a copy.
/// </summary>
public sealed record WadCopyOptions
{
    /// <summary>Gets whether a copy replaces the object that is in its slot. Without it, an occupied slot fails the copy.</summary>
    public bool Replace { get; init; }

    /// <summary>Gets whether the Lara of an older engine is replaced by the Lara that comes with WadTool when she is copied into a wad for TombEngine. Without it, she is converted.</summary>
    public bool UseShippedLara { get; init; }
}
