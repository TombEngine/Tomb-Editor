#nullable enable

using System.Numerics;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Lighting;

/// <summary>
/// The ambient light of a room as a game version can show it: an engine without light colors lights rooms in gray, so the editor stores the brightness of a color there, from 0 to 1.
/// </summary>
public static class RoomAmbientLight
{
    /// <summary>Converts an ambient light to what the game version can show: its brightness (luma) as a gray from 0 to 1 for a gray-only version, and the color itself otherwise.</summary>
    /// <param name="color">The color, each component from 0 to 2 where 1 is normal brightness.</param>
    /// <param name="version">The game version of the level.</param>
    /// <returns>The color to store.</returns>
    public static Vector3 ForVersion(Vector3 color, TRVersion.Game version)
        => EngineSpec.OfOrUnknown(version).Lights.HasColor ? color : Vector3.Clamp(new Vector3(color.GetLuma()), Vector3.Zero, Vector3.One);
}
