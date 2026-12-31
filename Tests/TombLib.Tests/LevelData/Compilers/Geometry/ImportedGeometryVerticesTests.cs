using System.IO;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;

namespace TombLib.Tests.LevelData.Compilers.Geometry;

/// <summary>
/// The classic level formats join the corners of an imported geometry that lie at one place, but not when the geometry shows its vertex colors and they differ: the hard edge between
/// two colors in the file stays hard in the level. The vertex count that the editor shows follows.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ImportedGeometryVerticesTests
{
    // Two triangles that meet at an edge, each with its own two corners there.
    private const string White = "1.0 1.0 1.0";
    private const string Gray = "0.25 0.25 0.25";

    [TestMethod]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    public void CornersOfTwoVertexColorsStayApart(TRVersion.Game version)
        => Assert.AreEqual(6, CountAddedVertices(version, White, Gray, ImportedGeometryLightingModel.VertexColors));

    [TestMethod]
    [DataRow(TRVersion.Game.TR2)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TR5)]
    public void CornersOfOneVertexColorAreJoined(TRVersion.Game version)
        => Assert.AreEqual(4, CountAddedVertices(version, Gray, Gray, ImportedGeometryLightingModel.VertexColors));

    [TestMethod]
    [DataRow(ImportedGeometryLightingModel.NoLighting)]
    [DataRow(ImportedGeometryLightingModel.TintAsAmbient)]
    [DataRow(ImportedGeometryLightingModel.CalculateFromLightsInRoom)]
    public void TheVertexColorsDoNotMatterToTheOtherLightingModels(ImportedGeometryLightingModel lightingModel)
        => Assert.AreEqual(4, CountAddedVertices(TRVersion.Game.TR4, White, Gray, lightingModel));

    // The vertices that the geometry adds to its room.
    private static int CountAddedVertices(TRVersion.Game version, string firstColor, string secondColor, ImportedGeometryLightingModel lightingModel)
        => CountVertices(version, firstColor, secondColor, lightingModel, withGeometry: true) - CountVertices(version, firstColor, secondColor, lightingModel, withGeometry: false);

    // The vertices of the compiled room, after checking that the count of the editor is the same.
    private static int CountVertices(TRVersion.Game version, string firstColor, string secondColor, ImportedGeometryLightingModel lightingModel, bool withGeometry)
    {
        Level level = CompileLevels.Build(Shape, version);
        Room room = level.ExistingRooms.Single();

        CompiledLevel compiled = CompiledLevel.Compile(level, compiler =>
        {
            var rooms = (Dictionary<Room, tr_room>)CompilerStateText.RequiredField(compiler, "_tempRooms");
            return Invariant.I(rooms[room].Vertices.Count);
        });

        room.GetGeometryStatistics(out int vertices, out _);
        Assert.AreEqual(compiled.State, Invariant.I(vertices), "The editor counts the vertices that the compiler makes.");

        return vertices;

        void Shape(LevelBuilder builder)
        {
            RoomBuilder hall = builder.AddRoom("Hall", 6, 6);

            if (!withGeometry)
                return;

            ImportedGeometry geometry = Load(builder.Level.Settings, firstColor, secondColor);
            hall.Add(new ImportedGeometryInstance { Model = geometry, Position = new Vector3(3000.0f, 300.0f, 3000.0f), LightingModel = lightingModel });
        }
    }

    private static ImportedGeometry Load(LevelSettings settings, string firstColor, string secondColor)
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory();

        try
        {
            string path = Path.Combine(folder.FullName, "fold.obj");
            TexturePictures.ColoredTiles(64, 64, 16, seed: 3).SaveToFile(Path.Combine(folder.FullName, "stone.png"));
            File.WriteAllText(Path.Combine(folder.FullName, "fold.mtl"), "newmtl Stone\nmap_Kd stone.png\n");
            File.WriteAllText(path, $"""
                mtllib fold.mtl
                o Fold
                usemtl Stone
                v 0 0 0 {firstColor}
                v 256 0 0 {firstColor}
                v 0 256 0 {firstColor}
                v 256 0 0 {secondColor}
                v 256 256 128 {secondColor}
                v 0 256 0 {secondColor}
                vt 0 0
                vt 1 0
                vt 0 1
                vt 1 1
                f 1/1 2/2 3/3
                f 4/2 5/4 6/3
                """);

            var geometry = new ImportedGeometry();
            ImportedGeometryInfo info = ImportedGeometryInfo.Default;
            info.Name = "Fold";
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
