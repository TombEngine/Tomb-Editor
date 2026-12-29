#nullable enable

namespace TombLib.LevelData.Engines;

/// <summary>Where an enemy lives.</summary>
public enum EnemyHabitat
{
    /// <summary>It walks, and does not go into deep water.</summary>
    Land,

    /// <summary>It walks on land and swims in water, and goes from one to the other where its limits let it.</summary>
    LandAndWater,

    /// <summary>It swims and stays in the water.</summary>
    Water,

    /// <summary>It flies.</summary>
    Air
}
