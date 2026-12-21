#nullable enable

namespace TombLib.LevelData.Compilers.Objects;

/// <summary>The rooms of a flip room pair that a sound source plays in; each engine writes them as flags of its own.</summary>
internal enum SoundSourceRooms
{
    /// <summary>A play mode that the compilers do not know: no flag is set.</summary>
    None,

    /// <summary>Only while the base room is shown.</summary>
    Base,

    /// <summary>Only while the flip room is shown.</summary>
    Alternate,

    /// <summary>Whichever room of the pair is shown.</summary>
    Both
}
