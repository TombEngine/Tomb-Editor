#nullable enable

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>The group of texture pages that a face takes its texture from. Faces of different groups never share a texture info.</summary>
public enum TextureDestination
{
    /// <summary>The pages of the rooms, which the objects of the classic engines share when the level asks for tight packing.</summary>
    RoomOrAggressive,

    /// <summary>The atlas of the moveables of TombEngine.</summary>
    Moveable,

    /// <summary>The atlas of the statics of TombEngine.</summary>
    Static,

    /// <summary>The pages that all objects of a classic engine share.</summary>
    Object
}
