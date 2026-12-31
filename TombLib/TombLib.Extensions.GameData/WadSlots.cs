using System;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Wad.Catalog;

namespace TombLib.Extensions.GameData;

/// <summary>
/// Turns the ids of the wad library into the slots of the extensions, and back.
/// </summary>
public static class WadSlots
{
    /// <summary>Gets the slot of an id.</summary>
    /// <param name="id">The id.</param>
    /// <returns>The slot.</returns>
    public static WadSlot GetSlot(IWadObjectId id) => id switch
    {
        WadMoveableId moveable => new WadSlot(WadObjectKind.Moveable, moveable.TypeId),
        WadStaticId wadStatic => new WadSlot(WadObjectKind.Static, wadStatic.TypeId),
        WadSpriteSequenceId sequence => new WadSlot(WadObjectKind.SpriteSequence, sequence.TypeId),
        _ => throw new ArgumentException("The id is of a kind that a wad has no slots for.", nameof(id))
    };

    /// <summary>Gets the id of a slot.</summary>
    /// <param name="slot">The slot.</param>
    /// <returns>The id.</returns>
    /// <exception cref="ArgumentException">The kind of the slot is not one of <see cref="WadObjectKind"/>.</exception>
    public static IWadObjectId GetId(WadSlot slot) => slot.Kind switch
    {
        WadObjectKind.Moveable => new WadMoveableId(slot.Number),
        WadObjectKind.Static => new WadStaticId(slot.Number),
        WadObjectKind.SpriteSequence => new WadSpriteSequenceId(slot.Number),
        _ => throw new ArgumentException("A wad has no slots of the kind " + slot.Kind + ".", nameof(slot))
    };

    /// <summary>Gets the name that an engine gives a slot.</summary>
    /// <param name="slot">The slot.</param>
    /// <param name="version">The engine.</param>
    /// <returns>The name. A slot that the engine has no name for gets one with its number.</returns>
    public static string GetName(WadSlot slot, TRVersion.Game version) => slot.Kind switch
    {
        WadObjectKind.Moveable => TrCatalog.GetMoveableName(version, slot.Number),
        WadObjectKind.Static => TrCatalog.GetStaticName(version, slot.Number),
        _ => TrCatalog.GetSpriteSequenceName(version, slot.Number)
    };
}
