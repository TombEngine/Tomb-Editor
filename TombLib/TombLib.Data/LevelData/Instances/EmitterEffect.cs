namespace TombLib.LevelData;

/// <summary>What an emitter shows.</summary>
public enum EmitterEffect
{
    /// <summary>One sprite that plays its frames.</summary>
    FlameSprite,

    /// <summary>A fire.</summary>
    Fire,

    /// <summary>The fire of a torch, which has flames of its own only in Tomb Raider 3.</summary>
    TorchFire,

    /// <summary>A flame that moves along the floor.</summary>
    MovingFire,

    /// <summary>Small jets out of the whole sector.</summary>
    FlameGrid,

    /// <summary>A strong jet of fire (<see cref="EmitterLook.Jet"/>).</summary>
    FlameJet,

    /// <summary>The jet of fire of Tomb Raider 3, which a small flame waits for.</summary>
    SideFlame,

    /// <summary>White smoke.</summary>
    WhiteSmoke,

    /// <summary>Black smoke, which darkens what is behind it.</summary>
    BlackSmoke,

    /// <summary>Thin smoke.</summary>
    Steam,

    /// <summary>Drops that fall down to a floor or to water (<see cref="EmitterLook.Waterfall"/>).</summary>
    Waterfall,

    /// <summary>Flies that glow (<see cref="EmitterLook.Spread"/>).</summary>
    Fireflies,

    /// <summary>Flies that darken what is behind them (<see cref="EmitterLook.Spread"/>).</summary>
    DarkFlies
}
