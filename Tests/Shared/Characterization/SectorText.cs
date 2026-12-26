using System.Globalization;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;

namespace TestSupport;

/// <summary>Describes sectors in the messages of failed tests, so that somebody can rebuild them in the editor.</summary>
public static class SectorText
{
    /// <summary>Gets the heights and the shape of a sector in clicks, as somebody can set them in the editor.</summary>
    public static string Describe(Sector sector)
    {
        return $"{sector.Type}, floor {Surface(sector.Floor)}, extra floor splits {Splits(sector.ExtraFloorSplits)}, ceiling {Surface(sector.Ceiling)}, extra ceiling splits {Splits(sector.ExtraCeilingSplits)}";

        static string Surface(SectorSurface surface)
        {
            string text = Corners(surface.XnZp, surface.XpZp, surface.XpZn, surface.XnZn);

            if (surface.DiagonalSplit != DiagonalSplit.None)
                text += $" with the diagonal split {surface.DiagonalSplit}";

            if (surface.StepHalfDetached)
            {
                (int atLowXEnd, int atHighXEnd) = surface.GetStepDiagonal();
                text += $" and a detached step half at {InClicks(atLowXEnd)} (low X) and {InClicks(atHighXEnd)} (high X)";
            }

            return text;
        }

        static string Splits(List<SectorSplit> splits)
            => splits.Count == 0 ? "none" : string.Join(" then ", splits.Select(static split => Corners(split.XnZp, split.XpZp, split.XpZn, split.XnZn)));

        static string Corners(int xnZp, int xpZp, int xpZn, int xnZn)
            => $"XnZp {InClicks(xnZp)}, XpZp {InClicks(xpZp)}, XpZn {InClicks(xpZn)}, XnZn {InClicks(xnZn)}";

        static string InClicks(int height)
            => (height / (double)Level.FullClickHeight).ToString("0.##", CultureInfo.InvariantCulture);
    }
}
