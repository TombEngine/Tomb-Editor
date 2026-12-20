using System.IO;
using TombLib.LevelData;
using TombLib.LevelData.IO;

namespace TombLib.Tests.LevelData.IO;

[TestClass]
public class Prj2GameVersionTests
{
    [TestMethod]
    public void EveryGameVersionIsSavedAndLoadedAsItIs()
    {
        foreach (TRVersion.Game version in TRVersion.AllVersions)
        {
            Level level = Level.CreateSimpleLevel(version);
            using var stream = new MemoryStream();

            Prj2Writer.SaveToPrj2(stream, level);
            stream.Position = 0;

            Assert.AreEqual(version, Prj2Loader.LoadFromPrj2OnlySettings("level.prj2", stream).GameVersion);
        }
    }
}
