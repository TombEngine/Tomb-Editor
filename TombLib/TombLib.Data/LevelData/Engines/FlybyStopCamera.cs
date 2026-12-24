#nullable enable

namespace TombLib.LevelData.Engines;

/// <summary>Which camera of a flyby sequence can keep the sequence from starting with its flag 15.</summary>
public enum FlybyStopCamera
{
    /// <summary>None: the engine does not know the flag.</summary>
    None,

    /// <summary>The first camera of the sequence.</summary>
    First,

    /// <summary>The last camera of the sequence.</summary>
    Last,

    /// <summary>The camera whose place among all flyby cameras of the level is the number of the sequence.</summary>
    AtSequenceNumber
}
