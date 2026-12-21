#nullable enable

using TombLib.LevelData.IO;

namespace WadTool.Operations;

/// <summary>
/// The reference wad of the newer engine: the wad whose character object replaces an incompatible one and whose data converts the moveables of an older game, when a wad or an object
/// goes to the newer engine.
/// </summary>
/// <param name="Path">The file of the reference wad.</param>
public sealed record TombEngineReferenceWad(string Path)
{
    /// <summary>Gets the reference wad that the program ships beside it.</summary>
    public static TombEngineReferenceWad Shipped { get; } = new(TombEngineConverter.ReferenceWadPath);
}
