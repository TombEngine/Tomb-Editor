#nullable enable

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>Numbers the texture infos of a level from zero on, in the order in which the faces ask for them.</summary>
internal sealed class TexInfoCounter
{
    /// <summary>Gets the number of texture infos.</summary>
    public int Count { get; private set; }

    /// <summary>Gets the number for a new texture info.</summary>
    public int Take()
        => Count++;
}
