using System.Numerics;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.Rendering.Graphics.Backends.Vulkan;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Preview;
using TombLib.Utils;

namespace TombLib.Tests.LevelData;

[TestClass]
public class ImportedGeometryTests
{
    [TestMethod]
    public void PickingScaledGeometryRespectsTheNearestWorldHitFromEitherSide()
    {
        var geometry = new ImportedGeometry();
        LoadQuad(geometry, 1.0f);
        var model = geometry.DirectXModel;
        Assert.IsNotNull(model);
        var bounds = model.Meshes[0].BoundingBox;
        var center = (bounds.Minimum + bounds.Maximum) * 0.5f;
        var transform = Matrix4x4.CreateScale(2.0f, 3.0f, 0.25f) * Matrix4x4.CreateRotationY(MathF.PI / 2.0f) *
            Matrix4x4.CreateTranslation(8192.0f, 1024.0f, 4096.0f);
        var target = Vector3.Transform(center, transform);

        foreach (var direction in new[] { Vector3.UnitX, -Vector3.UnitX })
        {
            var ray = new Ray(target - direction * 512.0f, direction);
            float nearest = 500.0f;
            Assert.IsFalse(model.TryPick(transform, ray, ref nearest));
            Assert.AreEqual(500.0f, nearest);

            nearest = float.PositiveInfinity;
            Assert.IsTrue(model.TryPick(transform, ray, ref nearest));
            Assert.AreEqual(512.0f, nearest, 0.01f);
            Assert.IsFalse(model.TryPick(Matrix4x4.CreateScale(0.0f), ray, ref nearest));
            Assert.AreEqual(512.0f, nearest, 0.01f);
        }
    }

    [TestMethod]
    public void ImportBuildsPickableTrianglesWithoutAGraphicsDevice()
    {
        var geometry = new ImportedGeometry();
        LoadQuad(geometry, 1.0f);
        var model = geometry.DirectXModel;
        Assert.IsNotNull(model);
        Assert.AreEqual(2, model.TotalTriangles);
        var mesh = model.Meshes.Single();
        Assert.IsTrue(mesh.BoundingBox.Maximum.X > mesh.BoundingBox.Minimum.X);

        foreach (var part in mesh.Submeshes.Values)
        {
            CollectionAssert.AreEqual(part.Indices, mesh.Indices.GetRange(part.BaseIndex, part.NumIndices));
            Assert.IsTrue(part.Indices.All(index => index >= 0 && index < mesh.Vertices.Count));
        }
    }

    [TestMethod]
    [TestCategory("Vulkan")]
    public void ReloadReplacesTheCachedPreviewOfTheSameGeometry()
    {
        if (Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") != "1")
            Assert.Inconclusive("Requires Vulkan validation layers.");

        using var device = new VkDevice(WindowSystem.Headless);
        using var preview = new WadObjectPreviewRenderer(device);
        var geometry = new ImportedGeometry();
        LoadQuad(geometry, 1.0f);
        Assert.IsTrue(preview.TryGetBounds(geometry, out var original));

        LoadQuad(geometry, 2.0f);
        Assert.IsTrue(preview.TryGetBounds(geometry, out var updated));
        Assert.AreEqual(original.Maximum.X * 2.0f, updated.Maximum.X, 0.001f);
        Assert.AreEqual(0, device.ValidationErrorCount);
    }

    [TestMethod]
    [DataRow(".obj")]
    [DataRow(".gltf")]
    [DataRow(".dae")]
    public void ExportedQuadKeepsItsTextureAndFacesOnReimport(string extension)
    {
        var directory = Directory.CreateTempSubdirectory();

        try
        {
            var input = WriteQuad(directory);
            var output = Path.Combine(directory.FullName, "exported" + extension);
            var settings = new IOGeometrySettings();
            var importer = BaseGeometryImporter.CreateForFile(input, settings, path => new ImportedGeometryTexture(path));
            var model = importer.ImportFromFile(input);
            var texture = Path.Combine(directory.FullName, "floor.png");
            model.UsedMaterials.Single().Path = texture;
            var exporter = BaseGeometryExporter.CreateForFile(output, settings, _ => texture);
            Assert.IsTrue(exporter.ExportToFile(model, output));

            var geometry = new ImportedGeometry();
            var info = ImportedGeometryInfo.Default;
            info.Path = output;
            geometry.Update(new LevelSettings(), [], info);
            Assert.IsNull(geometry.LoadException, geometry.LoadException?.ToString());
            Assert.IsNotNull(geometry.DirectXModel);
            Assert.AreEqual(2, geometry.DirectXModel.TotalTriangles);
            Assert.IsNotNull(geometry.DirectXModel.Meshes.Single().Submeshes.Values.Single().Material.Texture);
        }
        finally
        {
            directory.Delete(true);
        }
    }

    private static string WriteQuad(DirectoryInfo directory)
    {
        var path = Path.Combine(directory.FullName, "quad.obj");
        ImageC.Black.SaveToFile(Path.Combine(directory.FullName, "floor.png"));
        File.WriteAllText(Path.Combine(directory.FullName, "quad.mtl"), "newmtl Floor\nmap_Kd floor.png\n");
        File.WriteAllText(path, """
            mtllib quad.mtl
            o Floor
            usemtl Floor
            v 0 0 0
            v 100 0 0
            v 100 100 0
            v 0 100 0
            vt 0 0
            vt 1 0
            vt 1 1
            vt 0 1
            f 1/1 2/2 3/3 4/4
            """);
        return path;
    }

    private static void LoadQuad(ImportedGeometry geometry, float scale)
    {
        var directory = Directory.CreateTempSubdirectory();

        try
        {
            var info = ImportedGeometryInfo.Default;
            info.Scale = scale;
            info.Path = WriteQuad(directory);
            geometry.Update(new LevelSettings(), [], info);
            Assert.IsNull(geometry.LoadException, geometry.LoadException?.ToString());
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
