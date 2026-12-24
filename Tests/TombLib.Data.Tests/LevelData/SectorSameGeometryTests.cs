using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Data.Tests.LevelData;

/// <summary>Two sectors have the same geometry when everything that a replacement of the geometry takes over is equal.</summary>
[TestClass]
public sealed class SectorSameGeometryTests
{
    public static IEnumerable<object[]> Changes
        =>
        [
            ["type", (Action<Sector>)(static sector => sector.Type = SectorType.Wall)],
            ["flags", (Action<Sector>)(static sector => sector.Flags |= SectorFlags.Box)],
            ["solid", (Action<Sector>)(static sector => sector.ForceFloorSolid = true)],
            ["floor", (Action<Sector>)(static sector => sector.Floor.SetHeight(SectorEdge.XnZn, 256))],
            ["ceiling", (Action<Sector>)(static sector => sector.Ceiling.SetHeight(SectorEdge.XpZp, 4096))],
            ["split", (Action<Sector>)(static sector => sector.ExtraFloorSplits.Add(new SectorSplit(256)))],
            ["texture", (Action<Sector>)(static sector => sector.SetFaceTexture(SectorFace.Floor, new TextureArea { Texture = TextureInvisible.Instance }))]
        ];

    [TestMethod]
    [DynamicData(nameof(Changes))]
    public void AChange_IsSeen_AndUndoneByTheReplacement(string name, Action<Sector> change)
    {
        var level = Level.CreateSimpleLevel();
        Sector sector = level.Rooms[0].Sectors[3, 3];
        Sector before = sector.Clone();

        Assert.IsTrue(sector.HasSameGeometry(before));

        change(sector);

        Assert.IsFalse(sector.HasSameGeometry(before), name);
        Assert.IsFalse(before.HasSameGeometry(sector), name);

        sector.ReplaceGeometry(level, before);

        Assert.IsTrue(sector.HasSameGeometry(before), name);
    }
}
