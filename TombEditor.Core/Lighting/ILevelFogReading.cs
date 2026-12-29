#nullable enable

using TombLib.LevelData.Lighting.Fog;

namespace TombEditor.Lighting;

/// <summary>
/// The fog that the script of the game gives the level of one level session. The script is read in the background while the 3D view shows fog, and again when the user comes back to the program, so
/// a change of the script shows. <see cref="LevelFogReadMessage"/> tells that the fog is another one.
/// </summary>
public interface ILevelFogReading
{
    /// <summary>Gets the fog, or <see langword="null"/> as long as no script was read.</summary>
    LevelFog? Fog { get; }
}
