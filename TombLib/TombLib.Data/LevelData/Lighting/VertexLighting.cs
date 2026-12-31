#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;

namespace TombLib.LevelData.Lighting;

/// <summary>
/// Calculates the light that the baking of a room gives a single vertex: what each type of light adds, with the shadows of the sectors (<see cref="LightObstruction"/>).
/// </summary>
public static class VertexLighting
{
    private const float IntensityScale = 8192.0f;
    private const float ColorNormalization = 1.0f / 64.0f;
    private const float DistanceMargin = 64.0f;

    /// <summary>The light of a vertex that the game shows as normal brightness, on the scale of the calculation.</summary>
    internal const float NormalBrightness = 128.0f;

    /// <summary>
    /// Gets the lights that the baking of a room uses: the lights of the room whose static switch is on.
    /// </summary>
    public static LightInstance[] GetBakedLights(Room room)
    {
        var lights = new List<LightInstance>();

        foreach (var instance in room.Objects)
        {
            if (instance is LightInstance light && light.IsStaticallyUsed)
                lights.Add(light);
        }

        return lights.ToArray();
    }

    /// <summary>
    /// Calculates the color that the baking gives a vertex of a room before the colors of the vertices at one position are averaged: the ambient
    /// light of the room plus every light, never below zero, where 1 is normal brightness.
    /// </summary>
    public static Vector3 CalculateVertexColor(Room room, ReadOnlySpan<LightInstance> lights, Vector3 position, Vector3 normal, bool highQuality)
    {
        Vector3 color = room.Properties.AmbientLight * 128;

        foreach (var light in lights)
            color += CalculateLightForVertex(room, light, position, normal, true, highQuality);

        return Vector3.Max(color, Vector3.Zero) * (1.0f / 128.0f);
    }

    /// <summary>Calculates what a light adds to a vertex, on the scale where 128 is normal brightness.</summary>
    /// <param name="room">The room whose sectors throw the shadows.</param>
    /// <param name="light">The light, which adds nothing when it is off.</param>
    /// <param name="position">The position of the vertex, in the room.</param>
    /// <param name="normal">The normal of the vertex.</param>
    /// <param name="legacyPointLightModel">Whether a point or shadow light ignores the side that the vertex faces, as in the baking of rooms.</param>
    /// <param name="highQuality">Whether the shadows have the quality of the light, and not the one of the fast preview.</param>
    /// <returns>The light, which is negative for a color or an intensity below zero.</returns>
    public static Vector3 CalculateLightForVertex(Room room, LightInstance light, Vector3 position,
        Vector3 normal, bool legacyPointLightModel, bool highQuality)
        => CalculateLight(room, light, position, normal, legacyPointLightModel, highQuality, hasShadows: true);

    /// <summary>Calculates what a light adds to a vertex in the baking of rooms if no sector is in the way. The share of the light that gets past the sectors can be multiplied with it.</summary>
    /// <param name="room">The room.</param>
    /// <param name="light">The light, which adds nothing when it is off.</param>
    /// <param name="position">The position of the vertex, in the room.</param>
    /// <param name="normal">The normal of the vertex.</param>
    /// <returns>The light, on the scale where <see cref="NormalBrightness"/> is normal brightness.</returns>
    internal static Vector3 CalculateUnshadowedLight(Room room, LightInstance light, Vector3 position, Vector3 normal)
        => CalculateLight(room, light, position, normal, legacyPointLightModel: true, highQuality: false, hasShadows: false);

    private static Vector3 CalculateLight(Room room, LightInstance light, Vector3 position,
        Vector3 normal, bool legacyPointLightModel, bool highQuality, bool hasShadows)
    {
        if (!light.Enabled)
            return Vector3.Zero;

        return light.Type switch
        {
            LightType.Point or LightType.Shadow => CalculatePointLight(room, light, position, normal, legacyPointLightModel, highQuality, hasShadows),
            LightType.Effect => CalculateEffectLight(light, position),
            LightType.Sun => CalculateSunLight(room, light, position, normal, highQuality, hasShadows),
            LightType.Spot => CalculateSpotLight(room, light, position, normal, highQuality, hasShadows),
            _ => Vector3.Zero
        };
    }

    /// <summary>Tells whether a distance from a light with an outer range, in sectors, gets none of its light.</summary>
    internal static bool IsOutOfReach(float distance, float outerRange)
        => distance + DistanceMargin > outerRange * Level.SectorSizeUnit;

    private static Vector3 CalculatePointLight(Room room, LightInstance light, Vector3 position,
        Vector3 normal, bool legacyPointLightModel, bool highQuality, bool hasShadows)
    {
        Vector3 lightVector = position - light.Position;
        float distance = lightVector.Length();
        float outerRadius = light.OuterRange * Level.SectorSizeUnit;

        if (IsOutOfReach(distance, light.OuterRange))
            return Vector3.Zero;

        lightVector = Vector3.Normalize(lightVector);

        // Distance-based attenuation: 1.0 at inner range, fading to 0.0 at outer range
        float innerRadius = light.InnerRange * Level.SectorSizeUnit;
        float rangeDelta = outerRadius - innerRadius;
        float attenuation = rangeDelta > 0 ? Math.Clamp((outerRadius - distance) / rangeDelta, 0.0f, 1.0f) : 1.0f;

        if (attenuation <= 0.0f)
            return Vector3.Zero;

        // Diffuse factor: dot product of surface normal with light direction
        Vector3 effectiveDirection = legacyPointLightModel ? normal : -lightVector;
        float dotN = Vector3.Dot(effectiveDirection, normal);

        if (dotN <= 0)
            return Vector3.Zero;

        float raytraceResult = hasShadows ? LightObstruction.GetRaytraceResult(room, light, position, highQuality) : 1.0f;
        int diffuse = (int)(light.Intensity * IntensityScale);
        float finalIntensity = Math.Max(0, dotN * attenuation * raytraceResult) * diffuse;

        return finalIntensity * light.Color * ColorNormalization;
    }

    private static Vector3 CalculateEffectLight(LightInstance light, Vector3 position)
    {
        float distance = Math.Abs(Vector3.Distance(position, light.Position));

        if (IsOutOfReach(distance, light.OuterRange))
            return Vector3.Zero;

        // Effect lights only apply to vertices at the sector corners surrounding the light
        // TODO: winroomedit was supporting effect lights placed on vertical faces
        int x1 = (int)(Math.Floor(light.Position.X / Level.SectorSizeUnit) * Level.SectorSizeUnit);
        int z1 = (int)(Math.Floor(light.Position.Z / Level.SectorSizeUnit) * Level.SectorSizeUnit);
        int x2 = (int)(Math.Ceiling(light.Position.X / Level.SectorSizeUnit) * Level.SectorSizeUnit);
        int z2 = (int)(Math.Ceiling(light.Position.Z / Level.SectorSizeUnit) * Level.SectorSizeUnit);

        bool isAtCorner = (position.X == x1 || position.X == x2)
                       && (position.Z == z1 || position.Z == z2);

        if (!isAtCorner || position.Y > light.Position.Y)
            return Vector3.Zero;

        float finalIntensity = light.Intensity * IntensityScale * 0.25f;
        return finalIntensity * light.Color * ColorNormalization;
    }

    private static Vector3 CalculateSunLight(Room room, LightInstance light, Vector3 position,
        Vector3 normal, bool highQuality, bool hasShadows)
    {
        Vector3 lightDirection = light.GetDirection();
        float diffuse = Math.Clamp(-Vector3.Dot(lightDirection, normal), 0.0f, 1.0f);

        if (diffuse <= 0)
            return Vector3.Zero;

        float raytraceResult = hasShadows ? LightObstruction.GetRaytraceResult(room, light, position, highQuality) : 1.0f;
        float finalIntensity = diffuse * light.Intensity * IntensityScale * raytraceResult;

        if (finalIntensity < 0)
            return Vector3.Zero;

        return finalIntensity * light.Color * ColorNormalization;
    }

    private static Vector3 CalculateSpotLight(Room room, LightInstance light, Vector3 position,
        Vector3 normal, bool highQuality, bool hasShadows)
    {
        float outerRadius = light.OuterRange * Level.SectorSizeUnit;
        float distance = (position - light.Position).Length();

        if (IsOutOfReach(distance, light.OuterRange))
            return Vector3.Zero;

        Vector3 lightVector = Vector3.Normalize(position - light.Position);
        Vector3 lightDirection = light.GetDirection();

        // Cone angle check
        double cosAngle = Vector3.Dot(lightVector, lightDirection);
        double cosInner = Math.Cos(light.InnerAngle * (Math.PI / 180));
        double cosOuter = Math.Cos(light.OuterAngle * (Math.PI / 180));

        if (cosAngle < cosOuter)
            return Vector3.Zero;

        // Cone angular attenuation: 1.0 inside inner cone, fading to 0.0 at outer cone
        double coneDelta = cosOuter - cosInner;
        float coneFactor = coneDelta != 0 ? Math.Clamp((float)(1.0 - ((cosAngle - cosInner) / coneDelta)), 0.0f, 1.0f) : 1.0f;

        if (coneFactor <= 0.0f)
            return Vector3.Zero;

        // Distance attenuation
        float innerRadius = light.InnerRange * Level.SectorSizeUnit;
        float rangeDelta = outerRadius - innerRadius;
        float distAttenuation = 1.0f;

        if (distance >= innerRadius && rangeDelta > 0)
            distAttenuation = Math.Clamp(1.0f - ((distance - innerRadius) / rangeDelta), 0.0f, 1.0f);

        if (distAttenuation <= 0.0f)
            return Vector3.Zero;

        // Surface facing factor
        float surfaceDot = Math.Clamp(-Vector3.Dot(lightDirection, normal), 0.0f, 1.0f);

        if (surfaceDot <= 0.0f)
            return Vector3.Zero;

        float raytraceResult = hasShadows ? LightObstruction.GetRaytraceResult(room, light, position, highQuality) : 1.0f;
        float finalIntensity = distAttenuation * surfaceDot * coneFactor * light.Intensity * IntensityScale * raytraceResult;

        return finalIntensity * light.Color * ColorNormalization;
    }
}
