#nullable enable

namespace TombLib.LevelData.Analysis.Placeables;

/// <summary>The kinds of wad object that a level can use.</summary>
public enum PlaceableKind
{
    /// <summary>A moveable: an object with bones and animations.</summary>
    Moveable,

    /// <summary>A static mesh.</summary>
    Static,

    /// <summary>A sequence of sprites.</summary>
    SpriteSequence
}
