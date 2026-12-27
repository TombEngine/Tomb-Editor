#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace TombLib.LevelData.Lighting.Objects;

/// <summary>The lights of a room on the objects of TR4, which Direct3D lights for each vertex.</summary>
/// <param name="firstProp">The first slot of the moveables that the game lights brighter: all that are no creatures and no vehicles.</param>
internal sealed class Tr4ObjectLighting(uint firstProp) : RoomWideObjectLighting
{
    // The game keeps light in bytes, where 128 is the light 1.0.
    private static readonly Vector3 s_brightest = new(255.0f / 128.0f);

    /// <inheritdoc/>
    protected override float ShadowStrength => 2.0f;

    /// <inheritdoc/>
    public override IMeshLight OfMesh(Vector3 ambientLight, IReadOnlyList<GameLight> chosen, in ObjectPlace place, Vector3 meshOrigin)
    {
        bool isProp = place.Moveable is { } id && id.TypeId >= firstProp;
        Vector3 point = place.CenterOrTorso;

        foreach (GameLight light in chosen)
        {
            if (light.Type == LightType.Shadow)
            {
                ambientLight = Darken(ambientLight, light, point);
            }
            else if (isProp && light.Type == LightType.Point)
            {
                Vector3 added = light.Color * light.Intensity * light.FadeFromCenter(Vector3.Distance(light.Position, point));
                ambientLight = Vector3.Min(ambientLight + added, s_brightest);
            }
        }

        // The game measures each mesh as if its origin was at the point of the object.
        return new MeshLight(ambientLight, [.. chosen.Where(static light => light.Type != LightType.Shadow)], point - meshOrigin, spotStrength: isProp ? 2.0f : 1.0f);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The game leaves the fog bulbs out of its list for objects, but reads the intensities as if they were not there. So a light behind fog bulbs has the intensity of a light, or of a fog bulb,
    /// that stands before it (docs/open-work.md).
    /// </remarks>
    protected override float IntensityOf(IReadOnlyList<GameLight> lights, int index)
    {
        const float fogBulbIntensity = 1.0f;

        GameLight read = lights[index - lights.Take(index).Count(static light => light.Type == LightType.FogBulb)];
        return read.Type == LightType.FogBulb ? fogBulbIntensity : read.Intensity;
    }

    private sealed class MeshLight(Vector3 ambientLight, GameLight[] lights, Vector3 toPoint, float spotStrength) : IMeshLight
    {
        public Vector3 At(Vector3 position, Vector3 normal)
        {
            Vector3 light = ambientLight;
            position += toPoint;

            foreach (GameLight source in lights)
                light += source.Color * (source.Intensity * StrengthOf(source, position, normal));

            return Vector3.Min(light, s_brightest);
        }

        private float StrengthOf(in GameLight light, Vector3 position, Vector3 normal)
        {
            if (light.Type == LightType.Sun)
                return MathF.Max(-Vector3.Dot(normal, light.Direction), 0.0f);

            float strength = MathF.Max(Vector3.Dot(normal, GameLight.DirectionBetween(position, light.Position)), 0.0f)
                * light.FadeFromCenter(Vector3.Distance(position, light.Position));

            if (light.Type == LightType.Point)
                return 2.0f * strength;

            return light.CosineTo(position) > light.OuterCone ? spotStrength * strength : 0.0f;
        }
    }
}
