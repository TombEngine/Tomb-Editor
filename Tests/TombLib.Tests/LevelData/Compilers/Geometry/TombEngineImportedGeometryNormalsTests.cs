using System.IO;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.LevelData.Compilers.TombEngine;

namespace TombLib.Tests.LevelData.Compilers.Geometry;

/// <summary>
/// The TombEngine compiler keeps the edges of an imported geometry as they are in the file: hard where the normals of the file differ and smooth where they are the same, whatever the
/// vertex colors are. The model is a fold, two triangles that meet at an edge and lie in different planes.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class TombEngineImportedGeometryNormalsTests
{
    private const string White = "1.0 1.0 1.0";
    private const string Gray = "0.25 0.25 0.25";

    [TestMethod]
    [DataRow(ImportedGeometryLightingModel.VertexColors)]
    [DataRow(ImportedGeometryLightingModel.NoLighting)]
    [DataRow(ImportedGeometryLightingModel.TintAsAmbient)]
    [DataRow(ImportedGeometryLightingModel.CalculateFromLightsInRoom)]
    public void AnEdgeWithTwoNormalsStaysHard(ImportedGeometryLightingModel lightingModel)
        => Assert.AreEqual("6 vertices, hard", Describe(Gray, Gray, smooth: false, lightingModel));

    [TestMethod]
    [DataRow(ImportedGeometryLightingModel.VertexColors)]
    [DataRow(ImportedGeometryLightingModel.NoLighting)]
    [DataRow(ImportedGeometryLightingModel.TintAsAmbient)]
    [DataRow(ImportedGeometryLightingModel.CalculateFromLightsInRoom)]
    public void AnEdgeWithOneNormalStaysSmooth(ImportedGeometryLightingModel lightingModel)
        => Assert.AreEqual("4 vertices, smooth", Describe(Gray, Gray, smooth: true, lightingModel));

    [TestMethod]
    public void AChangeOfColorDoesNotMakeASmoothEdgeHard()
        => Assert.AreEqual("6 vertices, smooth", Describe(White, Gray, smooth: true, ImportedGeometryLightingModel.VertexColors));

    [TestMethod]
    public void AnEdgeWithTwoNormalsAndTwoColorsStaysHard()
        => Assert.AreEqual("6 vertices, hard", Describe(White, Gray, smooth: false, ImportedGeometryLightingModel.VertexColors));

    [TestMethod]
    [DataRow(White)]
    [DataRow(Gray)]
    public void TheSharpEdgesOptionMakesEveryEdgeHard(string firstColor)
        => Assert.AreEqual("6 vertices, hard", Describe(firstColor, Gray, smooth: true, ImportedGeometryLightingModel.VertexColors, sharpEdges: true));

    [TestMethod]
    [DataRow(Gray, "4 vertices, smooth")]
    [DataRow(White, "6 vertices, hard")]
    public void AFileWithoutNormalsIsJoinedByPlaceAndColor(string firstColor, string expected)
        => Assert.AreEqual(expected, Describe(firstColor, Gray, smooth: false, ImportedGeometryLightingModel.VertexColors, hasNormals: false));

    // The vertices of the fold, and whether its two faces have the same normals at the edge that they share.
    private static string Describe(string firstColor, string secondColor, bool smooth, ImportedGeometryLightingModel lightingModel, bool sharpEdges = false, bool hasNormals = true)
    {
        Level level = CompileLevels.Build(Shape, TRVersion.Game.TombEngine);
        Room room = level.ExistingRooms.Single();

        return CompiledLevel.Compile(level, compiler =>
        {
            var rooms = (Dictionary<Room, TombEngineRoom>)CompilerStateText.RequiredField(compiler, "_tempRooms");
            TombEngineRoom compiled = rooms[room];
            List<TombEnginePolygon> faces = compiled.Polygons.FindAll(static polygon => polygon.Shape == TombEnginePolygonShape.Triangle);

            Assert.AreEqual(2, faces.Count, "The room has the two triangles of the fold and no other.");

            int vertices = faces.SelectMany(static face => face.Indices).Distinct().Count();
            var normals = faces.ConvertAll(face => NormalsByPlace(compiled, face));
            List<Vector3> edge = [.. normals[0].Keys.Intersect(normals[1].Keys)];

            Assert.AreEqual(2, edge.Count, "The faces share an edge.");

            int same = edge.Count(place => Vector3.Distance(normals[0][place], normals[1][place]) < 0.001f);
            Assert.AreNotEqual(1, same, "Both ends of the edge are alike.");

            return Invariant.I(vertices) + " vertices, " + (same == 2 ? "smooth" : "hard");
        }).State;

        void Shape(LevelBuilder builder)
        {
            ImportedGeometry geometry = Load(builder.Level.Settings, firstColor, secondColor, smooth, hasNormals);
            builder.AddRoom("Hall", 6, 6).Add(new ImportedGeometryInstance
            {
                Model = geometry,
                Position = new Vector3(3000.0f, 300.0f, 3000.0f),
                LightingModel = lightingModel,
                SharpEdges = sharpEdges
            });
        }
    }

    private static Dictionary<Vector3, Vector3> NormalsByPlace(TombEngineRoom room, TombEnginePolygon face)
        => face.Indices.Zip(face.Normals).ToDictionary(corner => room.Vertices[corner.First].Position, corner => corner.Second);

    private static ImportedGeometry Load(LevelSettings settings, string firstColor, string secondColor, bool smooth, bool hasNormals)
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory();
        string firstNormal = hasNormals ? "/1" : string.Empty;
        string secondNormal = hasNormals ? smooth ? "/1" : "/2" : string.Empty;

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
                vn 0 0 1
                vn -0.408 -0.408 0.816
                f 1/1{firstNormal} 2/2{firstNormal} 3/3{firstNormal}
                f 4/2{secondNormal} 5/4{secondNormal} 6/3{secondNormal}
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
