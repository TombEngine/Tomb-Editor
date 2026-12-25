#nullable enable

using System;
using System.Diagnostics;
using System.Linq;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>Looks for texture infos with two equal corners, which show nothing. Only debug builds do this.</summary>
internal static class BrokenTexInfos
{
    /// <summary>Warns when a texture info that belongs to no animation has two equal corners.</summary>
    /// <param name="area">The area that the texture info is for.</param>
    /// <param name="corners">The corners of the texture info on its page.</param>
    /// <param name="reportWarning">Takes the warning.</param>
    [Conditional("DEBUG")]
    public static void Check(ChildTextureArea area, VectorInt2[] corners, Action<string> reportWarning)
    {
        int count = area.IsForTriangle ? 3 : 4;

        if (area.FrameNumber is null && corners.Take(count).Distinct().Count() < count)
            reportWarning("Compiled TexInfo " + area.TexInfoIndex + " is broken, coordinates are invalid.");
    }
}
