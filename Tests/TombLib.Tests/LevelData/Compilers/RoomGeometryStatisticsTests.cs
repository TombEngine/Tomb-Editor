using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>The number of faces that the editor shows for a room: the faces that the compiler of the engine writes.</summary>
[TestClass]
public class RoomGeometryStatisticsTests
{
    [TestMethod]
    public void AFaceWithATextureWiderThanAPage_CountsOnlyForTombEngine()
    {
        foreach (TRVersion.Game version in Enum.GetValues<TRVersion.Game>())
        {
            var builder = new LevelBuilder(version);
            Room room = builder.AddRoom("room", 4, 4).Room;
            var texture = new MemoryTexture(builder.Level.Settings, "wide.png", ImageC.CreateNew(512, 512));

            var wide = new TextureArea
            {
                Texture = texture,
                TexCoord0 = new Vector2(0, 0),
                TexCoord1 = new Vector2(300, 0),
                TexCoord2 = new Vector2(300, 300),
                TexCoord3 = new Vector2(0, 300)
            };

            foreach (Sector sector in room.Sectors)
                _ = sector.SetFaceTexture(SectorFace.Floor, wide);

            builder.Build();
            room.GetGeometryStatistics(out _, out int faces);

            Assert.AreEqual(version == TRVersion.Game.TombEngine ? 4 : 0, faces, version.ToString());
        }
    }
}
