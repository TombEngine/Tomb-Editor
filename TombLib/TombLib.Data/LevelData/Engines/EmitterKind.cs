namespace TombLib.LevelData.Engines;

/// <summary>The emitters of fire, smoke, water and flies that the games have.</summary>
public enum EmitterKind
{
    /// <summary>The first flame emitter: a large fire, or a jet by its OCB.</summary>
    Flame,

    /// <summary>The second flame emitter: a small fire in front of its place, as on a torch at a wall.</summary>
    TorchFlame,

    /// <summary>The third flame emitter: small jets out of the whole sector.</summary>
    FlameGrid,

    /// <summary>The flame emitter of Tomb Raider 3 that blows out of a wall in bursts.</summary>
    SideFlame,

    /// <summary>White smoke.</summary>
    WhiteSmoke,

    /// <summary>Black smoke, which darkens what is behind it.</summary>
    BlackSmoke,

    /// <summary>Thin smoke, which the games call steam.</summary>
    Steam,

    /// <summary>A waterfall of single drops, which the OCB makes wider.</summary>
    Waterfall,

    /// <summary>A swarm of fireflies, or of dark flies by its OCB.</summary>
    Fireflies
}
