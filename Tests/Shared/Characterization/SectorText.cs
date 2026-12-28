using System.Globalization;
using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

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

    /// <summary>Gets the textures of the faces of a sector in their order, which decides the order of the faces in a compiled level. A picture has the number of its place in the list.</summary>
    public static string DescribeTextures(Sector sector, IReadOnlyList<Texture> pictures)
    {
        return string.Join(", ", sector.GetFaceTextures().Select(entry => $"{entry.Key} {Describe(entry.Value)}"));

        string Describe(TextureArea area)
        {
            string name = area.Texture is null ? "none" : area.Texture == TextureInvisible.Instance ? "invisible" : pictures.TakeWhile(picture => picture != area.Texture).Count().ToString(CultureInfo.InvariantCulture);

            return $"{name} {Point(area.TexCoord0)} {Point(area.TexCoord1)} {Point(area.TexCoord2)} {Point(area.TexCoord3)} of {Point(area.ParentArea.Start)} {Point(area.ParentArea.End)}"
                + $" {area.BlendMode}{(area.DoubleSided ? " double-sided" : string.Empty)}";
        }

        static string Point(Vector2 point)
            => string.Create(CultureInfo.InvariantCulture, $"{point.X:0.##}/{point.Y:0.##}");
    }
}
