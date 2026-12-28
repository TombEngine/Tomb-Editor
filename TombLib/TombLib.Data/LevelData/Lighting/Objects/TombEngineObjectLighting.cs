#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombLib.Utils;

namespace TombLib.LevelData.Lighting.Objects;

/// <summary>The lights of the rooms on the objects of TombEngine: the strongest ones nearby, also from the rooms around. The game lights each pixel, and this the vertices.</summary>
internal sealed class TombEngineObjectLighting : ObjectLighting
{
    private const int MaxLights = 8;
    private const float MaxDistance = 20.0f * Level.SectorSizeUnit;
    private const float ObjectRadius = 2.0f * Level.SectorSizeUnit;

    /// <inheritdoc/>
    public override bool LightsStaticMeshes => true;

    /// <inheritdoc/>
    public override int PortalsToNeighbors => 2;

    /// <inheritdoc/>
    public override GameLight[] Choose(IReadOnlyList<GameLight> lights, in ObjectPlace place)
    {
        var chosen = new List<(GameLight Light, float Strength)>();

        foreach (GameLight light in lights)
        {
            if (light.Type == LightType.FogBulb || light.Type == LightType.Sun && light.IsOfNeighbor)
                continue;

            float strength = light.Intensity * light.Intensity * light.Color.GetLuma();

            if (light.Type != LightType.Sun)
            {
                float distance = Vector3.Distance(light.Position, place.Origin);

                if (light.OuterRange <= 0.0f || distance >= MaxDistance || distance > light.OuterRange + ObjectRadius)
                    continue;

                // Below zero for a light that ends before the origin of the object, which can still reach a part of it.
                strength *= 1.0f - (distance / light.OuterRange);
            }

            chosen.Add((light, strength));
        }

        return [.. (chosen.Count > MaxLights ? chosen.OrderByDescending(static known => known.Strength).Take(MaxLights) : chosen).Select(static known => known.Light)];
    }

    /// <inheritdoc/>
    public override IMeshLight OfMesh(Vector3 ambientLight, IReadOnlyList<GameLight> chosen, in ObjectPlace place, Vector3 meshOrigin)
        => new MeshLight(ambientLight, [.. chosen]);

    private sealed class MeshLight(Vector3 ambientLight, GameLight[] lights) : IMeshLight
    {
        // The game keeps light at half of its value, and limits what one light gives to 1.0 of that.
        private static readonly Vector3 s_brightestOfOne = new(2.0f);

        public Vector3 At(Vector3 position, Vector3 normal)
        {
            Vector3 light = Vector3.Zero;
            float shadow = 0.0f;

            foreach (GameLight source in lights)
            {
                // The game multiplies the color by the intensity twice.
                Vector3 color = source.Color * (source.Intensity * source.Intensity);

                if (source.Type == LightType.Sun)
                {
                    light += color * MathF.Max(-Vector3.Dot(normal, source.Direction), 0.0f);
                    continue;
                }

                color *= source.FadeFromInnerRange(Vector3.Distance(position, source.Position));
                float facing = MathF.Max(Vector3.Dot(normal, GameLight.DirectionBetween(position, source.Position)), 0.0f);

                if (source.Type == LightType.Shadow)
                    shadow += ShadowOf(color.X / 2.0f, facing);
                else
                    light += Vector3.Min(color * (facing * ConeShareOf(source, position)), s_brightestOfOne);
            }

            return Vector3.Max(ambientLight - new Vector3(MathF.Min(shadow, 1.0f)) + light, Vector3.Zero);
        }

        // Of the color of a shadow bulb the shader takes only the red part.
        private static float ShadowOf(float strength, float facing)
            => 4.0f * MathF.Min((strength * 0.33f) + (strength * facing * 0.66f), 1.0f);

        private static float ConeShareOf(in GameLight light, Vector3 position)
        {
            if (light.Type != LightType.Spot)
                return 1.0f;

            float cosine = light.CosineTo(position);

            if (cosine <= light.OuterCone)
                return 0.0f;

            return cosine >= light.InnerCone ? 1.0f : (cosine - light.OuterCone) / (light.InnerCone - light.OuterCone);
        }
    }
}
