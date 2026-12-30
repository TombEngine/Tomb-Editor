using System.Numerics;

namespace TombEditor.Rendering.Particles;

/// <summary>A particle as it is at one moment.</summary>
/// <param name="Position">The place, measured from the emitter.</param>
/// <param name="Width">The width in units of the level.</param>
/// <param name="Height">The height in units of the level.</param>
/// <param name="Angle">How far it is turned in the picture, in radians.</param>
/// <param name="Color">The color that its sprite is multiplied with.</param>
/// <param name="Age">The part of its life that is over, from 0 to 1.</param>
/// <param name="IsOfFire">Whether it has the sprites of a plain fire, and not those of the jets and the smoke.</param>
internal readonly record struct Particle(Vector3 Position, float Width, float Height, float Angle, Vector3 Color, float Age, bool IsOfFire)
{
    /// <summary>Gets which sprite of its sequence the particle has. Only the waterfall and the flies use it, and the others find their sprite by their age or their brightness.</summary>
    public int Picture { get; init; }
}
