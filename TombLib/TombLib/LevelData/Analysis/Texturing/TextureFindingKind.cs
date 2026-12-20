#nullable enable

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>What a finding of the texture consistency check is about.</summary>
public enum TextureFindingKind
{
    /// <summary>A face shows its texture squeezed: one world unit along one direction of the face shows many more pixels than along the other.</summary>
    Stretched,

    /// <summary>A face shows its texture much larger or smaller than most faces with the same texture do.</summary>
    Scale,

    /// <summary>A texture breaks at an edge where turning or mirroring the texture of one face makes it run on seamlessly.</summary>
    Turned,

    /// <summary>A texture breaks at an edge where the same texture would run on seamlessly if the face showed it shifted (or scaled) to continue its neighbor.</summary>
    Misaligned
}
