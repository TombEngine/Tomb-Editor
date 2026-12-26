using System.IO;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Compilers.RoomMeshes;

/// <summary>The blend mode of an imported geometry whose texture is half transparent, in a TombEngine level.</summary>
[TestClass]
[DoNotParallelize]
public sealed class TombEngineImportedGeometryBlendModeTests
{
    [TestMethod]
    [DataRow(false, BlendMode.AlphaBlend)]
    [DataRow(true, BlendMode.AlphaTest)]
    public void TheAlphaTestOptionReplacesAlphaBlendingOnly(bool useAlphaTest, BlendMode expected)
    {
        Level level = CompileLevels.Build(builder => builder.AddRoom("Hall", 6, 6).Add(new ImportedGeometryInstance
        {
            Model = Load(builder.Level.Settings),
            Position = new Vector3(3000.0f, 300.0f, 3000.0f),
            UseAlphaTestInsteadOfAlphaBlend = useAlphaTest
        }), TRVersion.Game.TombEngine);

        List<TombEnginePolygon> faces = CompiledRooms.Of(level).TombEngine(level.ExistingRooms.Single()).Polygons;

        Assert.AreEqual((byte)expected, faces.Single(static face => face.Shape == TombEnginePolygonShape.Triangle).BlendMode);
        Assert.IsTrue(faces.Any(static face => face.Shape == TombEnginePolygonShape.Quad && face.BlendMode == (byte)BlendMode.Normal), "The faces of the room are opaque.");
    }

    private static ImportedGeometry Load(LevelSettings settings)
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory();

        try
        {
            ImageC picture = ImageC.CreateNew(64, 64);
            picture.Fill(new ColorC(200, 100, 50, 128));
            picture.SaveToFile(Path.Combine(folder.FullName, "glass.png"));

            string path = Path.Combine(folder.FullName, "pane.obj");
            File.WriteAllText(Path.Combine(folder.FullName, "pane.mtl"), "newmtl Glass\nmap_Kd glass.png\n");
            File.WriteAllText(path, """
                mtllib pane.mtl
                o Pane
                usemtl Glass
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
            info.Name = "Pane";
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
