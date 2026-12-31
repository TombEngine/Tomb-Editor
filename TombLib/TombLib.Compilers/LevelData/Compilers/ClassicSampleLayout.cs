#nullable enable

namespace TombLib.LevelData.Compilers;

/// <summary>How a classic level file holds the samples of its sounds.</summary>
internal enum ClassicSampleLayout
{
    /// <summary>One block of samples, and behind it the place of each in the block.</summary>
    OneBlock,

    /// <summary>None: the samples are in MAIN.SFX.</summary>
    InMainSfx,

    /// <summary>One sample after the other, each behind its size.</summary>
    Waves,

    /// <summary>One sample after the other, each compressed as MS-ADPCM and behind its two sizes.</summary>
    CompressedWaves
}
