#nullable enable

using System.Collections.Generic;
using System.Numerics;

namespace TombLib.LevelData.Lighting.Objects;

/// <summary>The lights of a room on the objects of TR5, which measures each light once for a mesh.</summary>
internal sealed class Tr5ObjectLighting : RoomWideObjectLighting
{
    private const float SunStrength = 0.75f;

    /// <inheritdoc/>
    protected override float ShadowStrength => 1.0f;

    /// <inheritdoc/>
    public override IMeshLight OfMesh(Vector3 ambientLight, IReadOnlyList<GameLight> chosen, in ObjectPlace place, Vector3 meshOrigin)
    {
        var rays = new List<DirectedMeshLight.Ray>();

        foreach (GameLight light in chosen)
        {
            if (light.Type == LightType.Shadow)
            {
                ambientLight = Darken(ambientLight, light, place.CenterOrTorso);
                continue;
            }

            if (light.Type == LightType.Sun)
            {
                rays.Add(new(-light.Direction, light.Color * SunStrength, DirectedMeshLight.Facing.FrontOnly));
                continue;
            }

            Vector3 color = light.Color * light.FadeFromCenter(Vector3.Distance(light.Position, meshOrigin));
            rays.Add(new(GameLight.DirectionBetween(meshOrigin, light.Position), color,
                light.Type == LightType.Point ? DirectedMeshLight.Facing.AllAroundSquared : DirectedMeshLight.Facing.FrontOnly));
        }

        return new DirectedMeshLight(ambientLight, rays);
    }

    /// <inheritdoc/>
    /// <remarks>The level file has it for shadow bulbs only. Every other light has the strength of its color.</remarks>
    protected override float IntensityOf(IReadOnlyList<GameLight> lights, int index)
        => lights[index].Type == LightType.Shadow ? lights[index].Intensity : 1.0f;
}
