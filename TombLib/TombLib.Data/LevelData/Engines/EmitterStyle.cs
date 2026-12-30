namespace TombLib.LevelData.Engines;

/// <summary>The families of games by the look of their fire and smoke.</summary>
public enum EmitterStyle
{
    /// <summary>Tomb Raider 1 and 2: a flame is a sprite that plays its frames.</summary>
    Sprites,

    /// <summary>Tomb Raider 3: every flame has particles of its own.</summary>
    Tr3,

    /// <summary>Tomb Raider 4 and TRNG: all fires share one cluster of particles, and the OCB changes its size or makes it a jet.</summary>
    Tr4,

    /// <summary>Tomb Raider 5: as Tomb Raider 4, with a few other OCBs.</summary>
    Tr5,

    /// <summary>Tomb Engine: as Tomb Raider 4, with other sizes and sprites, jets in every direction and the color of the object.</summary>
    TombEngine
}
