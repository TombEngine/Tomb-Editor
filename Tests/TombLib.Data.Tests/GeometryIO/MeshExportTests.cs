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

    [TestMethod]
    [DataRow(".gltf")]
    [DataRow(".dae")]
    [DataRow(".x3d")]
    public void AFileOfTheUserStays_AndNoHelperFileIsLeft(string extension)
    {
        string[] own = [Path.Combine(_folder, "_proxy.obj"), Path.Combine(_folder, "_proxy.mtl")];

        foreach (string file in own)
            File.WriteAllText(file, "own");

        Export("Mesh", Path.Combine(_folder, "Mesh" + extension));

        foreach (string file in own)
            Assert.AreEqual("own", File.ReadAllText(file));

        CollectionAssert.IsSubsetOf(GetFiles(_folder), new[] { "_proxy.obj", "_proxy.mtl", "Mesh" + extension, "Mesh.bin", "Mesh_0.png" });

        string written = File.ReadAllText(Path.Combine(_folder, "Mesh" + extension));

        StringAssert.Contains(written, "Mesh_0.png");
        Assert.IsFalse(written.Contains(_folder, StringComparison.Ordinal), "The picture is named without its folder.");
    }

    [TestMethod]
    [DataRow(".gltf")]
    [DataRow(".dae")]
    [DataRow(".x3d")]
    public void ExportsIntoOneFolderAtOnce_DoNotMeet(string extension)
    {
        Parallel.For(0, 8, index => Export("Mesh" + index, Path.Combine(_folder, "Mesh" + index + extension)));

        Assert.AreEqual(8, GetFiles(_folder).Count(file => file.EndsWith(extension, StringComparison.Ordinal)));
        Assert.AreEqual(0, GetFiles(_folder).Count(static file => file.EndsWith(".obj", StringComparison.Ordinal) || file.EndsWith(".mtl", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void TheSameMeshGivesTheSameFile()
    {
        string file = Path.Combine(_folder, "Mesh.gltf");

        Export("Mesh", file);

        string first = File.ReadAllText(file);

        Export("Mesh", file);

        Assert.AreEqual(first, File.ReadAllText(file));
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
