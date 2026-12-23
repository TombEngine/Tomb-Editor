#nullable enable

using System;

namespace TombEditor.Commands.Spatial;

/// <summary>Rounds the measures of the answers of the Space group.</summary>
internal static class Units
{
    /// <summary>Rounds a height or a length to whole world units.</summary>
    /// <param name="value">The value, in world units.</param>
    /// <returns>The rounded value.</returns>
    public static int Round(float value)
        => (int)MathF.Round(value);

    /// <summary>Rounds a number of sectors to hundredths.</summary>
    /// <param name="value">The value, in sectors.</param>
    /// <returns>The rounded value.</returns>
    public static float Sectors(float value)
        => MathF.Round(value * 100.0f) / 100.0f;
}
