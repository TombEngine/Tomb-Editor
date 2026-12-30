using System.Linq;
using System.Numerics;
using TombLib.GeometryIO;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Data.Tests.GeometryIO;

/// <summary>The files that the export of one mesh writes, and those that it leaves alone.</summary>
[TestClass]
public sealed class MeshExportTests
{
    private string _folder = string.Empty;

    [TestInitialize]
    public void CreateFolder()
        => _folder = Directory.CreateTempSubdirectory("MeshExport-").FullName;

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, true);

    [TestMethod]
    [DataRow("Cube.001 (red)", "Cube.001 (red)")]
    [DataRow("", "UntitledMesh")]
    [DataRow("Lara: head", "Lara_ head")]
    [DataRow("Cube|1", "Cube_1")]
    [DataRow("..\\Other", ".._Other")]
    [DataRow("../Other", ".._Other")]
    public void ThePicturesHaveTheNameOfTheMesh_WhichIsNoPath(string name, string expected)
    {
        string folder = Directory.CreateDirectory(Path.Combine(_folder, "In")).FullName;

        Export(name, Path.Combine(folder, "Mesh.obj"));

        CollectionAssert.AreEquivalent(new[] { "Mesh.mtl", "Mesh.obj", expected + "_0.png" }, GetFiles(folder));
        Assert.AreEqual(0, Directory.GetFiles(_folder).Length, "Nothing is written above the folder.");
    }

    private static void Export(string name, string file)
    {
        var texture = new TextureArea
        {
            Texture = new WadTexture(ImageC.CreateNew(8, 8)),
            TexCoord1 = new Vector2(0.0f, 8.0f),
            TexCoord2 = new Vector2(8.0f, 8.0f)
        };

        var mesh = new WadMesh
        {
            Name = name,
            VertexPositions = [Vector3.Zero, new Vector3(0, 64, 0), new Vector3(64, 64, 0)],
            VertexNormals = [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ],
            VertexColors = [Vector3.One, Vector3.One, Vector3.One],
            Polys = [new WadPolygon { Index1 = 1, Index2 = 2, Shape = WadPolygonShape.Triangle, Texture = texture }]
        };

        var settings = new IOGeometrySettings { Export = true };

        Assert.IsTrue(BaseGeometryExporter.CreateForFile(file, settings, static _ => string.Empty).ExportToFile(WadMesh.PrepareForExport(file, settings, mesh), file));
    }

    private static string[] GetFiles(string folder)
        => [.. Directory.GetFiles(folder).Select(static file => Path.GetFileName(file))];
}
