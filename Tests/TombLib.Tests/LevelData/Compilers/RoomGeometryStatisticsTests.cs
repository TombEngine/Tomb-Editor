using System.IO;
using System.Numerics;
using TestSupport;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;
using TombLib.Wad;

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
    public void ADoubleSidedFaceOfAnImportedGeometry_CountsTwiceWhereTheCompilerWritesBothSides()
    {
        foreach (TRVersion.Game version in Enum.GetValues<TRVersion.Game>())
        {
            var builder = new LevelBuilder(version);
            RoomBuilder room = builder.AddRoom("room", 4, 4);
            room.Add(new ImportedGeometryInstance { Model = LoadTriangle(builder.Level.Settings), Position = new Vector3(2048.0f, 256.0f, 2048.0f) });

            builder.Build();
            room.Room.GetGeometryStatistics(out _, out int faces);

            Assert.AreEqual(WritesBothSides(version) ? 2 : 1, faces, version.ToString());
        }
    }

    [TestMethod]
    public void ADoubleSidedFaceOfARoom_CountsTwiceWhereTheCompilerWritesBothSides()
    {
        foreach (TRVersion.Game version in Enum.GetValues<TRVersion.Game>())
        {
            Level level = CompileLevels.Build(static builder => builder.AddRoom("room", 4, 4), version);
            Room room = level.ExistingRooms.First();
            room.GetGeometryStatistics(out _, out int before);

            TextureArea twoSided = room.Sectors[1, 1].GetFaceTexture(SectorFace.Floor);
            twoSided.DoubleSided = true;
            _ = room.Sectors[1, 1].SetFaceTexture(SectorFace.Floor, twoSided);
            room.GetGeometryStatistics(out _, out int faces);

            Assert.AreEqual(WritesBothSides(version) ? 1 : 0, faces - before, version.ToString());
        }
    }

    [TestMethod]
    public void TheFacesOfAMergedStaticMesh_CountAsTheCompilerWritesThem()
    {
        foreach (TRVersion.Game version in Enum.GetValues<TRVersion.Game>())
        {
            Level level = CompileLevels.Build(static builder => builder.AddRoom("room", 4, 4), version);
            Room room = level.ExistingRooms.First();
            WadMesh mesh = level.Settings.WadTryGetStatic(new WadStaticId(0)).Mesh;
            WadPolygon poly = mesh.Polys.First(static polygon => !polygon.IsTriangle);
            room.GetGeometryStatistics(out _, out int before);

            mesh.Polys.Clear();
            mesh.Polys.Add(poly);
            poly.Texture.DoubleSided = true;
            mesh.Polys.Add(poly);
            (poly.Index1, poly.Index2, poly.Index3) = (poly.Index0, poly.Index0, poly.Index0);
            mesh.Polys.Add(poly);

            level.Settings.AutoStaticMeshMerges.Add(new AutoStaticMeshMergeEntry(0, true, false, false, false, level.Settings));
            room.AddObject(level, new StaticInstance { WadObjectId = new WadStaticId(0), Position = new Vector3(2048.0f, 0.0f, 2048.0f) });
            room.GetGeometryStatistics(out _, out int faces);

            Assert.AreEqual(WritesBothSides(version) ? 3 : 2, faces - before, $"{version}: a plain face, one with two sides, and one without an area.");
        }
    }

    private static bool WritesBothSides(TRVersion.Game version)
        => version is TRVersion.Game.TR1 or TRVersion.Game.TR1X or TRVersion.Game.TR2 or TRVersion.Game.TR2X or TRVersion.Game.TombEngine;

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
