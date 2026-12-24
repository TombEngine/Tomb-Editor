#nullable enable

using TombLib.LevelData;

namespace TombEditor.Tests.Composition;

/// <summary>The heights of the corners of a floor in the world.</summary>
internal readonly record struct Ground(int XnZp, int XpZp, int XpZn, int XnZn)
{
    public static Ground Of(Room room, Sector sector)
        => new Ground(sector.Floor.XnZp, sector.Floor.XpZp, sector.Floor.XpZn, sector.Floor.XnZn).Raised(room.Position.Y);

    public Ground Raised(int amount, bool xnZp = true, bool xpZp = true, bool xpZn = true, bool xnZn = true)
        => new(XnZp + (xnZp ? amount : 0), XpZp + (xpZp ? amount : 0), XpZn + (xpZn ? amount : 0), XnZn + (xnZn ? amount : 0));
}
