#nullable enable

using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData.Lighting;

/// <summary>
/// Finds how much of a light the sectors of a room let through to a point: rays from the point to samples around the light are followed through the sectors.
/// </summary>
public static class LightObstruction
{
    private static bool RayTraceCheckFloorCeiling(Room room, int x, int y, int z, int xLight, int zLight)
    {
        int currentX = (x / (int)Level.SectorSizeUnit) - (x > xLight ? 1 : 0);
        int currentZ = (z / (int)Level.SectorSizeUnit) - (z > zLight ? 1 : 0);

        if (currentX < 0 || currentX >= room.NumXSectors ||
            currentZ < 0 || currentZ >= room.NumZSectors)
        {
            return false;
        }

        Sector sector = room.Sectors[currentX, currentZ];
        int floorMin = Clicks.FromWorld(sector.Floor.Min);
        int ceilingMax = Clicks.FromWorld(sector.Ceiling.Max);
        int yClicks = Clicks.FromWorld(y);

        return floorMin <= yClicks && ceilingMax >= yClicks;
    }

    private static bool RayTraceX(Room room, int x, int y, int z, int xLight, int yLight, int zLight)
    {
        int deltaX;
        int deltaY;
        int deltaZ;

        int minX;
        int maxX;

        yLight = -yLight;
        y = -y;

        int yPoint = y;
        int zPoint = z;

        if (x <= xLight)
        {
            deltaX = xLight - x;
            deltaY = yLight - y;
            deltaZ = zLight - z;

            minX = x;
            maxX = xLight;
        }
        else
        {
            deltaX = x - xLight;
            deltaY = y - yLight;
            deltaZ = z - zLight;

            minX = xLight;
            maxX = x;

            yPoint = yLight;
            zPoint = zLight;
        }

        if (deltaX == 0)
            return true;

        int fracX = (((minX >> 10) + 1) << 10) - minX;
        int currentX = ((minX >> 10) + 1) << 10;
        int currentZ = (deltaZ * fracX / (deltaX + 1)) + zPoint;
        int currentY = (deltaY * fracX / (deltaX + 1)) + yPoint;

        if (currentX > maxX)
            return true;

        do
        {
            int currentXsector = currentX / (int)Level.SectorSizeUnit;
            int currentZsector = currentZ / (int)Level.SectorSizeUnit;

            if (currentZsector < 0 || currentXsector >= room.NumXSectors || currentZsector >= room.NumZSectors)
            {
                if (currentX == maxX)
                    return true;
            }
            else
            {
                int currentYclick = -Clicks.FromWorld(currentY, RoundingMethod.Integer);

                if (currentXsector > 0)
                {
                    Sector currentSector = room.Sectors[currentXsector - 1, currentZsector];

                    if ((Clicks.FromWorld(currentSector.Floor.XnZp, RoundingMethod.Integer) + Clicks.FromWorld(currentSector.Floor.XnZn, RoundingMethod.Integer)) / 2 > currentYclick ||
                        (Clicks.FromWorld(currentSector.Ceiling.XnZp, RoundingMethod.Integer) + Clicks.FromWorld(currentSector.Ceiling.XnZn, RoundingMethod.Integer)) / 2 < currentYclick ||
                        currentSector.Type == SectorType.Wall)
                    {
                        return false;
                    }
                }

                if (currentX == maxX)
                {
                    return true;
                }

                if (currentXsector > 0)
                {
                    var currentSector = room.Sectors[currentXsector - 1, currentZsector];
                    var nextSector = room.Sectors[currentXsector, currentZsector];

                    if ((Clicks.FromWorld(currentSector.Floor.XpZn, RoundingMethod.Integer) + Clicks.FromWorld(currentSector.Floor.XpZp, RoundingMethod.Integer)) / 2 > currentYclick ||
                        (Clicks.FromWorld(currentSector.Ceiling.XpZn, RoundingMethod.Integer) + Clicks.FromWorld(currentSector.Ceiling.XpZp, RoundingMethod.Integer)) / 2 < currentYclick ||
                        currentSector.Type == SectorType.Wall ||
                        (Clicks.FromWorld(nextSector.Floor.XnZp, RoundingMethod.Integer) + Clicks.FromWorld(nextSector.Floor.XnZn, RoundingMethod.Integer)) / 2 > currentYclick ||
                        (Clicks.FromWorld(nextSector.Ceiling.XnZp, RoundingMethod.Integer) + Clicks.FromWorld(nextSector.Ceiling.XnZn, RoundingMethod.Integer)) / 2 < currentYclick ||
                        nextSector.Type == SectorType.Wall)
                    {
                        return false;
                    }
                }
            }

            currentX += (int)Level.SectorSizeUnit;
            currentZ += (deltaZ << 10) / (deltaX + 1);
            currentY += (deltaY << 10) / (deltaX + 1);
        }
        while (currentX <= maxX);

        return true;
    }

    private static bool RayTraceZ(Room room, int x, int y, int z, int xLight, int yLight, int zLight)
    {
        int deltaX;
        int deltaY;
        int deltaZ;

        int minZ;
        int maxZ;

        yLight = -yLight;
        y = -y;

        int yPoint = y;
        int xPoint = x;

        if (z <= zLight)
        {
            deltaX = xLight - x;
            deltaY = yLight - y;
            deltaZ = zLight - z;

            minZ = z;
            maxZ = zLight;
        }
        else
        {
            deltaX = x - xLight;
            deltaY = y - yLight;
            deltaZ = z - zLight;

            minZ = zLight;
            maxZ = z;

            xPoint = xLight;
            yPoint = yLight;
        }

        if (deltaZ == 0)
            return true;

        int fracZ = (((minZ >> 10) + 1) << 10) - minZ;
        int currentZ = ((minZ >> 10) + 1) << 10;
        int currentX = (deltaX * fracZ / (deltaZ + 1)) + xPoint;
        int currentY = (deltaY * fracZ / (deltaZ + 1)) + yPoint;

        if (currentZ > maxZ)
            return true;

        do
        {
            int currentXsector = currentX / (int)Level.SectorSizeUnit;
            int currentZsector = currentZ / (int)Level.SectorSizeUnit;

            if (currentXsector < 0 || currentZsector >= room.NumZSectors || currentXsector >= room.NumXSectors)
            {
                if (currentZ == maxZ)
                    return true;
            }
            else
            {
                int currentYclick = -Clicks.FromWorld(currentY, RoundingMethod.Integer);

                if (currentZsector > 0)
                {
                    var currentSector = room.Sectors[currentXsector, currentZsector - 1];

                    if ((Clicks.FromWorld(currentSector.Floor.XpZn, RoundingMethod.Integer) + Clicks.FromWorld(currentSector.Floor.XnZn, RoundingMethod.Integer)) / 2 > currentYclick ||
                        (Clicks.FromWorld(currentSector.Ceiling.XpZn, RoundingMethod.Integer) + Clicks.FromWorld(currentSector.Ceiling.XnZn, RoundingMethod.Integer)) / 2 < currentYclick ||
                        currentSector.Type == SectorType.Wall)
                    {
                        return false;
                    }
                }

                if (currentZ == maxZ)
                {
                    return true;
                }

                if (currentZsector > 0)
                {
                    var currentSector = room.Sectors[currentXsector, currentZsector - 1];
                    var nextSector = room.Sectors[currentXsector, currentZsector];

                    if ((Clicks.FromWorld(currentSector.Floor.XnZp, RoundingMethod.Integer) + Clicks.FromWorld(currentSector.Floor.XpZp, RoundingMethod.Integer)) / 2 > currentYclick ||
                        (Clicks.FromWorld(currentSector.Ceiling.XnZp, RoundingMethod.Integer) + Clicks.FromWorld(currentSector.Ceiling.XpZp, RoundingMethod.Integer)) / 2 < currentYclick ||
                        currentSector.Type == SectorType.Wall ||
                        (Clicks.FromWorld(nextSector.Floor.XpZn, RoundingMethod.Integer) + Clicks.FromWorld(nextSector.Floor.XnZn, RoundingMethod.Integer)) / 2 > currentYclick ||
                        (Clicks.FromWorld(nextSector.Ceiling.XpZn, RoundingMethod.Integer) + Clicks.FromWorld(nextSector.Ceiling.XnZn, RoundingMethod.Integer)) / 2 < currentYclick ||
                        nextSector.Type == SectorType.Wall)
                    {
                        return false;
                    }
                }
            }

            currentZ += (int)Level.SectorSizeUnit;
            currentX += (deltaX << 10) / (deltaZ + 1);
            currentY += (deltaY << 10) / (deltaZ + 1);
        }
        while (currentZ <= maxZ);

        return true;
    }

    private static bool LightRayTrace(Room room, Vector3 position, Vector3 lightPosition)
    {
        return !(
        RayTraceCheckFloorCeiling(room, (int)position.X, (int)position.Y, (int)position.Z, (int)lightPosition.X, (int)lightPosition.Z) &&
        RayTraceX(room, (int)position.X, (int)position.Y, (int)position.Z, (int)lightPosition.X, (int)lightPosition.Y, (int)lightPosition.Z) &&
        RayTraceZ(room, (int)position.X, (int)position.Y, (int)position.Z, (int)lightPosition.X, (int)lightPosition.Y, (int)lightPosition.Z));
    }

    private static int GetLightSampleCount(LightInstance light, LightQuality defaultQuality = LightQuality.Low)
    {
        LightQuality quality = light.Quality == LightQuality.Default ? defaultQuality : light.Quality;

        return quality switch
        {
            LightQuality.Medium => 3,
            LightQuality.High => 5,
            _ => 1
        };
    }

    private static float GetSampleSumFromLightTracing(int numSamples, Room room, Vector3 position, LightInstance light)
    {
        // Fast path for single-sample case
        if (numSamples == 1)
        {
            if (!light.IsObstructedByRoomGeometry)
                return 1.0f;

            return LightRayTrace(room, position, light.Position) ? 0.0f : 1.0f;
        }

        // Multi-sample: grid of XZ offsets around the light position (Y fixed at 0)
        int halfSamples = numSamples / 2;
        float sampleSum = 0.0f;

        for (int sx = -halfSamples; sx <= halfSamples; sx++)
        {
            for (int sz = -halfSamples; sz <= halfSamples; sz++)
            {
                if (!light.IsObstructedByRoomGeometry)
                {
                    sampleSum++;
                    continue;
                }

                var sampleOffset = new Vector3(sx * 256, 0, sz * 256);

                if (!LightRayTrace(room, position, light.Position + sampleOffset))
                    sampleSum++;
            }
        }

        return sampleSum / (numSamples * numSamples);
    }

    /// <summary>Gets the share of a light that reaches a point, which is all of it for the types that no sector can block.</summary>
    /// <param name="room">The room whose sectors throw the shadows.</param>
    /// <param name="light">The light.</param>
    /// <param name="position">The point, in the room.</param>
    /// <param name="highQuality">Whether the quality of the light sets the number of rays, instead of the single ray of the fast preview.</param>
    /// <returns>The share, from 0 to 1.</returns>
    public static float GetRaytraceResult(Room room, LightInstance light, Vector3 position, bool highQuality)
    {
        if (light.Type is LightType.Effect or LightType.FogBulb)
            return 1.0f;

        float result = GetSampleSumFromLightTracing(GetSamplesPerAxis(room, light, highQuality), room, position, light);
        return result < 0.000001f ? 0.0f : result;
    }

    /// <summary>Gets the number of samples of a light along each of the two axes.</summary>
    internal static int GetSamplesPerAxis(Room room, LightInstance light, bool highQuality)
        => highQuality ? GetLightSampleCount(light, room.Level.Settings.DefaultLightQuality) : 1;
}
