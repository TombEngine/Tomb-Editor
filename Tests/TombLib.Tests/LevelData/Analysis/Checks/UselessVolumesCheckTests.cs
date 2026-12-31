using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;

namespace TombLib.Tests.LevelData.Analysis.Checks;

/// <summary>The check for trigger volumes in a level whose game has none.</summary>
[TestClass]
public class UselessVolumesCheckTests
{
    [TestMethod]
    [DataRow(TRVersion.Game.TR4, 2)]
    [DataRow(TRVersion.Game.TombEngine, 0)]
    public void EachVolumeIsAFindingOfItsOwn_ExceptInTombEngine(TRVersion.Game game, int expected)
    {
        var builder = new LevelBuilder(game);
        Room room = builder.AddRoom("Room", 6, 6).Room;
        VolumeInstance[] volumes = [new BoxVolumeInstance(), new SphereVolumeInstance()];

        foreach (VolumeInstance volume in volumes)
        {
            volume.Position = new System.Numerics.Vector3(2.5f * Level.SectorSizeUnit, 0.0f, 3.5f * Level.SectorSizeUnit);
            room.AddObject(builder.Level, volume);
        }

        LevelFinding[] findings = [.. new UselessVolumesCheck().Run(builder.Build())];

        CollectionAssert.AreEqual(volumes[..expected], findings.Select(static finding => finding.Object).ToArray());

        foreach (LevelFinding finding in findings)
        {
            Assert.AreEqual(LevelFindingSeverity.Information, finding.Severity);
            Assert.AreSame(room, finding.Room);
            Assert.AreEqual(new VectorInt2(2, 3), finding.Sector);
            StringAssert.Contains(finding.Message.ToString(), "TR4 has no volumes");
        }
    }
}
