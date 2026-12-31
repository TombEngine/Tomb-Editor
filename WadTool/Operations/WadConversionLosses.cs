#nullable enable

using System.Collections.Generic;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>What a wad loses when it is converted to the newer engine.</summary>
/// <param name="WithoutSlot">The objects for which the newer engine has no slot.</param>
/// <param name="Overwritten">The objects whose slot another one takes.</param>
/// <param name="AnimatedTextures">The number of animated texture sets.</param>
/// <param name="Notes">Whether the wad has notes.</param>
internal sealed record WadConversionLosses(IReadOnlyList<IWadObjectId> WithoutSlot, IReadOnlyList<IWadObjectId> Overwritten, int AnimatedTextures, bool Notes)
{
    /// <summary>Gets a value indicating whether nothing is lost.</summary>
    public bool IsEmpty => WithoutSlot.Count == 0 && Overwritten.Count == 0 && AnimatedTextures == 0 && !Notes;
}
