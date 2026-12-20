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

    private static void LoadQuad(ImportedGeometry geometry, float scale)
    {
        var directory = Directory.CreateTempSubdirectory();

        try
        {
            var info = ImportedGeometryInfo.Default;
            info.Scale = scale;
            info.Path = Path.Combine(directory.FullName, "quad.obj");
            ImageC.Black.SaveToFile(Path.Combine(directory.FullName, "floor.png"));
            File.WriteAllText(Path.Combine(directory.FullName, "quad.mtl"), "newmtl Floor\nmap_Kd floor.png\n");
            File.WriteAllText(info.Path, """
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

            geometry.Update(new LevelSettings(), [], info);
            Assert.IsNull(geometry.LoadException, geometry.LoadException?.ToString());
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
