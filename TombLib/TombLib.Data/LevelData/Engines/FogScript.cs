#nullable enable

namespace TombLib.LevelData.Engines;

/// <summary>Where a game reads the fog of a level from.</summary>
public enum FogScript
{
    /// <summary>Nowhere: the fog is always the same.</summary>
    None,

    /// <summary>The compiled script of TR4, <c>script.dat</c>.</summary>
    Tr4Script,

    /// <summary>The compiled script of TRNG: the one of TR4 with a block of its own at the end.</summary>
    TrngScript,

    /// <summary>The game flow of TRX, <c>gameflow.json5</c>.</summary>
    TrxGameFlow,

    /// <summary>The game flow of Tomb Engine, <c>Gameflow.lua</c>.</summary>
    TombEngineGameFlow
}
