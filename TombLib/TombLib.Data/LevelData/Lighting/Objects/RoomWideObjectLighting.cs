#nullable enable

using System.Collections.Generic;
using System.Numerics;

namespace TombLib.LevelData.Lighting.Objects;

/// <summary>The lights of a room on the objects of TR4 and TR5: all that reach the object count.</summary>
internal abstract class RoomWideObjectLighting : ObjectLighting
{
    /// <summary>Gets how much a shadow bulb of the intensity 1.0 takes from the ambient light.</summary>
    protected abstract float ShadowStrength { get; }

    /// <inheritdoc/>
    public override GameLight[] Choose(IReadOnlyList<GameLight> lights, in ObjectPlace place)
    {
        var chosen = new List<GameLight>();
        Vector3 point = place.CenterOrTorso;

        for (int i = 0; i < lights.Count; i++)
        {
            GameLight light = lights[i];

            if (light.Type != LightType.FogBulb && Reaches(light, point))
                chosen.Add(light with { Intensity = IntensityOf(lights, i) });
        }

        return [.. chosen];
    }

    /// <summary>Gives the intensity that the game reads for a light.</summary>
    /// <param name="lights">The lights of the room.</param>
    /// <param name="index">The place of the light among them.</param>
    protected abstract float IntensityOf(IReadOnlyList<GameLight> lights, int index);

    /// <summary>Takes a shadow bulb from the ambient light.</summary>
    /// <param name="ambientLight">The ambient light.</param>
    /// <param name="shadow">The shadow bulb.</param>
    /// <param name="point">The point where the object is measured.</param>
    protected Vector3 Darken(Vector3 ambientLight, in GameLight shadow, Vector3 point)
    {
        float strength = ShadowStrength * shadow.Intensity * shadow.FadeFromInnerRange(Vector3.Distance(shadow.Position, point));
        return Vector3.Max(ambientLight - new Vector3(strength), Vector3.Zero);
    }

    private static bool Reaches(in GameLight light, Vector3 point)
    {
        if (light.Type == LightType.Sun)
            return true;

        if (Vector3.Distance(light.Position, point) >= light.OuterRange)
            return false;

        return light.Type != LightType.Spot || light.CosineTo(point) > light.OuterCone;
    }
}
