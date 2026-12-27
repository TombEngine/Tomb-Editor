#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.Lighting.Objects;

/// <summary>The lights of a room on the objects of TR1 and TR2, as TRX lights them: only the brightest light counts, measured at the center of the object, without its color.</summary>
internal sealed class Tr2ObjectLighting : ObjectLighting
{
    /// <inheritdoc/>
    public override GameLight[] Choose(IReadOnlyList<GameLight> lights, in ObjectPlace place)
    {
        GameLight? brightest = null;
        float strength = 0.0f;

        foreach (GameLight light in lights)
        {
            float other = StrengthOf(light, place.Center);

            if (other > strength)
                (brightest, strength) = (light, other);
        }

        return brightest is { } chosen ? [chosen] : [];
    }

    /// <inheritdoc/>
    public override IMeshLight OfMesh(Vector3 ambientLight, IReadOnlyList<GameLight> chosen, in ObjectPlace place, Vector3 meshOrigin)
    {
        var rays = new DirectedMeshLight.Ray[chosen.Count];

        for (int i = 0; i < rays.Length; i++)
        {
            Vector3 color = new(2.0f * StrengthOf(chosen[i], place.Center));
            rays[i] = new(GameLight.DirectionBetween(place.Center, chosen[i].Position), color, DirectedMeshLight.Facing.AllAround);
        }

        return new DirectedMeshLight(new Vector3(ambientLight.GetLuma()), rays);
    }

    // The light has half of its strength at half of the outer range, and no end.
    private static float StrengthOf(in GameLight light, Vector3 point)
    {
        float half = light.OuterRange * light.OuterRange / 4.0f;
        return half > 0.0f ? light.Intensity * half / (half + Vector3.DistanceSquared(light.Position, point)) : 0.0f;
    }
}
