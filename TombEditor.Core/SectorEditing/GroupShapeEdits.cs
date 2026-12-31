using System;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEditing;
using TombLib.LevelData.SectorEnums;
using TombLib.Rendering;

namespace TombEditor.SectorEditing;

/// <summary>
/// The shapes that the drag tools of the 3D view give a surface of the sectors of a region: a ramp, a quarter pipe, a half pipe, a bowl, a pyramid, and the terrain of a height map. They change
/// the sectors only; the caller rebuilds the geometry.
/// </summary>
public static class GroupShapeEdits
{
    /// <summary>Gives a surface of the sectors of a region the shape of a drag tool. The shape is laid over the bounds of the region; only the corners of the sectors of the region move.</summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="arrow">The arrow of the selection, which the shape rises toward.</param>
    /// <param name="tool">The tool that names the shape, from <see cref="EditorToolType.Ramp"/> to <see cref="EditorToolType.Pyramid"/>.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="heightScale">The height of the shape, in steps.</param>
    /// <param name="step">The step height, in world units.</param>
    /// <param name="precise">Whether the height is in quarter steps instead.</param>
    /// <param name="stepped">Whether each sector stays flat, so the shape has steps between the sectors.</param>
    public static void ApplyShape(Room room, SectorRegion region, ArrowType arrow, EditorToolType tool, SectorVerticalPart vertical, double heightScale, int step, bool precise, bool stepped)
    {
        RectangleInt2 area = region.Bounds;
        arrow = SectorArrowEdit.ForWholeSectors(arrow);

        if (precise)
            heightScale /= 4;

        bool linearShape = tool <= EditorToolType.HalfPipe;
        bool uniformShape = tool >= EditorToolType.HalfPipe;
        bool step90 = arrow <= ArrowType.EdgeW;
        bool turn90 = arrow == ArrowType.EdgeW || arrow == ArrowType.EdgeE;
        bool reverseX = (arrow == ArrowType.EdgeW || arrow == ArrowType.CornerSW || arrow == ArrowType.CornerNW) ^ uniformShape;
        bool reverseZ = (arrow == ArrowType.EdgeS || arrow == ArrowType.CornerSW || arrow == ArrowType.CornerSE) ^ uniformShape;
        bool uniformAlign = arrow != ArrowType.EntireFace && tool > EditorToolType.HalfPipe && step90;

        double sizeX = area.Width + (stepped ? 0 : 1);
        double sizeZ = area.Height + (stepped ? 0 : 1);
        double grainBias = uniformShape ? (!step90 ? 0 : 1) : 0;
        double grainX = (1 + grainBias) / sizeX / (uniformAlign && turn90 ? 2 : 1);
        double grainZ = (1 + grainBias) / sizeZ / (uniformAlign && !turn90 ? 2 : 1);

        for (int w = area.X0, x = 0; w < area.X0 + sizeX + 1; w++, x++)
        {
            for (int h = area.Y0, z = 0; h != area.Y0 + sizeZ + 1; h++, z++)
            {
                double currX = linearShape && !turn90 && step90 ? 0 : grainX * (reverseX ? sizeX - x : x) - (uniformAlign && turn90 ? 0 : grainBias);
                double currZ = linearShape && turn90 && step90 ? 0 : grainZ * (reverseZ ? sizeZ - z : z) - (uniformAlign && !turn90 ? 0 : grainBias);
                int height = (int)(Math.Round(ShapeHeight(tool, currX, currZ) * heightScale) * step);

                if (!stepped)
                {
                    SectorRegionCorners.ModifyHeight(room, w, h, vertical, height, region);
                }
                else if (region.Contains(w, h))
                {
                    SectorHeights.Raise(room, w, h, vertical, height, false);
                    room.Sectors[w, h].FixHeights();
                }
            }
        }
    }

    /// <summary>
    /// Raises a surface of the sectors of a region by a height map. The map is laid over the bounds of the region; only the corners of the sectors of the region move.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="region">The sectors.</param>
    /// <param name="arrow">The arrow of the selection, which the heights rise toward.</param>
    /// <param name="vertical">The surface.</param>
    /// <param name="heightMap">The heights, each a part of the whole height, at least one for each corner of the bounds; of a larger map the corners read every n-th height.</param>
    /// <param name="heightScale">The whole height, in steps.</param>
    /// <param name="step">The step height, in world units.</param>
    /// <param name="precise">Whether the height is in quarter steps instead.</param>
    /// <param name="raw">Whether the heights reach the bounds of the region at their full size instead of fading out toward them.</param>
    public static void ApplyHeightMap(Room room, SectorRegion region, ArrowType arrow, SectorVerticalPart vertical, float[,] heightMap, float heightScale, int step, bool precise, bool raw)
    {
        RectangleInt2 area = region.Bounds;
        arrow = SectorArrowEdit.ForWholeSectors(arrow);

        if (precise)
            heightScale /= 4;

        bool allFace = arrow == ArrowType.EntireFace;
        bool step90 = arrow <= ArrowType.EdgeW;
        bool turn90 = arrow == ArrowType.EdgeW || arrow == ArrowType.EdgeE;
        bool reverseX = arrow == ArrowType.EdgeW || arrow == ArrowType.CornerSW || arrow == ArrowType.CornerNW;
        bool reverseZ = arrow == ArrowType.EdgeS || arrow == ArrowType.CornerSW || arrow == ArrowType.CornerSE;

        float smoothGrainX = (float)(allFace || (step90 && !turn90) ? Math.PI : Math.PI * 0.5f) / (area.Width + 1);
        float smoothGrainZ = (float)(allFace || (step90 && turn90) ? Math.PI : Math.PI * 0.5f) / (area.Height + 1);

        for (int w = area.X0, x = 0; w < area.X1 + 2; w++, x++)
        {
            for (int h = area.Y0, z = 0; h != area.Y1 + 2; h++, z++)
            {
                double smoothFactor = raw ? 1 : Math.Sin(smoothGrainX * (reverseX ? area.Width + 1 - x : x)) * Math.Sin(smoothGrainZ * (reverseZ ? area.Height + 1 - z : z));

                int currX = x * (heightMap.GetLength(0) / (area.Width + 2));
                int currZ = z * (heightMap.GetLength(1) / (area.Height + 2));
                SectorRegionCorners.ModifyHeight(room, w, h, vertical, (int)Math.Round(heightMap[currX, currZ] * smoothFactor * heightScale) * step, region);
            }
        }
    }

    // The height of a shape, as a part of its whole height, at a place that runs from 0 to 1 toward the arrow, or from -1 to 1 across a shape that is the same on both sides.
    private static double ShapeHeight(EditorToolType tool, double x, double z)
    {
        switch (tool)
        {
            case EditorToolType.Ramp:
                return x + z;

            case EditorToolType.Pyramid:
                return 1 - Math.Max(Math.Abs(x), Math.Abs(z));

            default:
                double round = Math.Sqrt(1 - Math.Pow(x, 2) - Math.Pow(z, 2));

                if (double.IsNaN(round))
                    round = 0;

                return tool == EditorToolType.QuarterPipe ? 1 - round : round;
        }
    }
}
