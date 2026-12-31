#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.Engines;
using TombLib.Utils;

namespace TombLib.LevelData.Lighting.Objects;

/// <summary>
/// The lights of a room on the objects of TR3, as TRX lights them: the last sun and the brightest bulb give a ray each, and every bulb in reach, the brightest too, raises the ambient light.
/// </summary>
/// <param name="shareOfRoomLight">
/// How much of the ambient light of the room, of the sun and of the brightest bulb an object gets: 1.0 is as much as the room.
/// What the bulbs add to the ambient light does not depend on it.
/// </param>
internal sealed class Tr3ObjectLighting(float shareOfRoomLight) : ObjectLighting
{
    // The level file can hold more, but TRX keeps it in a signed word.
    private const float MaxIntensity = short.MaxValue / (float)LightRules.FileIntensityOfOne;

    // The game adds the bulbs to the ambient light at half their strength, in each of its lighting models.
    private const float BulbInAmbientLight = 0.5f;

    // The game keeps the color of the bulb at its place in bytes, where 128 is the light 1.0.
    private static readonly Vector3 s_brightestBulb = new(255.0f / 128.0f);

    /// <inheritdoc/>
    public override GameLight[] Choose(IReadOnlyList<GameLight> lights, in ObjectPlace place)
    {
        var chosen = new List<GameLight>();
        GameLight? sun = null;

        foreach (GameLight light in lights)
        {
            // Of several suns the last one counts.
            if (light.Type == LightType.Sun)
                sun = light;
            else if (StrengthOf(light, place.CenterOrTorso) > 0.0f)
                chosen.Add(light);
        }

        if (sun is { } last)
            chosen.Add(last);

        return [.. chosen];
    }

    /// <inheritdoc/>
    public override IMeshLight OfMesh(Vector3 ambientLight, IReadOnlyList<GameLight> chosen, in ObjectPlace place, Vector3 meshOrigin)
    {
        Vector3 point = place.CenterOrTorso;
        float ambient = ambientLight.GetLuma() * shareOfRoomLight;
        var rays = new List<DirectedMeshLight.Ray>();
        GameLight? brightest = null;
        float strength = 0.0f;

        foreach (GameLight light in chosen)
        {
            if (light.Type == LightType.Sun)
            {
                // The level file has no intensity for a sun.
                rays.Add(new(-light.Direction, light.Color * shareOfRoomLight, DirectedMeshLight.Facing.FrontOnly));
                continue;
            }

            float other = StrengthOf(light, point);
            ambient += other * BulbInAmbientLight;

            if (other > strength)
                (brightest, strength) = (light, other);
        }

        if (brightest is { } bulb)
            rays.Add(new(GameLight.DirectionBetween(point, bulb.Position), Vector3.Min(bulb.Color * strength, s_brightestBulb) * shareOfRoomLight, DirectedMeshLight.Facing.FrontOnly));

        return new DirectedMeshLight(new Vector3(ambient), rays);
    }

    // The game takes the distance and the range in different units, so a bulb reaches twice as far as in the rooms.
    private static float StrengthOf(in GameLight light, Vector3 point)
        => MathF.Min(light.Intensity, MaxIntensity) * light.FadeFromCenter(Vector3.Distance(light.Position, point) / 2.0f);
}
