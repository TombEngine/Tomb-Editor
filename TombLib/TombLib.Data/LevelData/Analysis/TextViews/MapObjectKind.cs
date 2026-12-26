#nullable enable

namespace TombLib.LevelData.Analysis.TextViews;

/// <summary>The kind of an object that the top-down text map shows, each with its own symbol.</summary>
public enum MapObjectKind
{
    /// <summary>Lara, the moveable of the player.</summary>
    Lara,

    /// <summary>A moveable other than Lara: an enemy, a pickup, a door, a switch, a trap and so on.</summary>
    Moveable,

    /// <summary>A static mesh.</summary>
    Static,

    /// <summary>A light.</summary>
    Light,

    /// <summary>A camera.</summary>
    Camera,

    /// <summary>A flyby camera.</summary>
    FlybyCamera,

    /// <summary>A sink.</summary>
    Sink,

    /// <summary>A sound source.</summary>
    SoundSource,

    /// <summary>A sprite.</summary>
    Sprite,

    /// <summary>A box or sphere volume.</summary>
    Volume,

    /// <summary>An imported geometry.</summary>
    ImportedGeometry,

    /// <summary>A memo of the builder.</summary>
    Memo
}
