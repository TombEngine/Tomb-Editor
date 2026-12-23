using System.IO;
using System.Numerics;
using TestSupport;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>The number of faces that the editor shows for a room: the faces that the compiler of the engine writes.</summary>
[TestClass]
[DoNotParallelize]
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
    [TestMethod]
    public void ADoubleSidedFaceOfAnImportedGeometry_CountsTwiceWhereTheEngineDrawsOneSideOnly()
    {
        foreach (TRVersion.Game version in Enum.GetValues<TRVersion.Game>())
        {
            var builder = new LevelBuilder(version);
            RoomBuilder room = builder.AddRoom("room", 4, 4);
            room.Add(new ImportedGeometryInstance { Model = LoadTriangle(builder.Level.Settings), Position = new Vector3(2048.0f, 256.0f, 2048.0f) });

            builder.Build();
            room.Room.GetGeometryStatistics(out _, out int faces);

            bool drawsOneSideOnly = version is TRVersion.Game.TR1 or TRVersion.Game.TR1X or TRVersion.Game.TR2 or TRVersion.Game.TR2X;
            Assert.AreEqual(drawsOneSideOnly ? 2 : 1, faces, version.ToString());
        }
    }

    // One triangle, whose material says by its name that it has two sides.
    private static ImportedGeometry LoadTriangle(LevelSettings settings)
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory();

        try
        {
            string path = Path.Combine(folder.FullName, "triangle.obj");
            TexturePictures.ColoredTiles(64, 64, 16, seed: 3).SaveToFile(Path.Combine(folder.FullName, "stone.png"));
            File.WriteAllText(Path.Combine(folder.FullName, "triangle.mtl"), $"newmtl {Material.Material_OpaqueDoubleSided}_Stone\nmap_Kd stone.png\n");
            File.WriteAllText(path, $"""
                mtllib triangle.mtl
                o Triangle
                usemtl {Material.Material_OpaqueDoubleSided}_Stone
                v 0 0 0
                v 256 0 0
                v 0 256 0
                vt 0 0
                vt 1 0
                vt 0 1
                f 1/1 2/2 3/3
                """);

            var geometry = new ImportedGeometry();
            ImportedGeometryInfo info = ImportedGeometryInfo.Default;
            info.Name = "Triangle";
            info.Path = path;
            info.MappedUV = true;

            settings.ImportedGeometries.Add(geometry);
            settings.ImportedGeometryUpdate(geometry, info);
            Assert.IsNotNull(geometry.LoadedModel, geometry.LoadException?.ToString());

            return geometry;
        }
        finally
        {
            folder.Delete(true);
        }
    }
}
