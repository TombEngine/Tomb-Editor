using System.Numerics;
using TombLib.GeometryIO;
using TombLib.GeometryIO.Importers;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombLib.Tests.GeometryIO.Importers;

[TestClass]
public sealed class MetasequoiaImporterTests
{
    [TestMethod]
    public void FacesUseTheirOwnTextureDimensionsAcrossUntexturedMaterialSlots()
    {
        var directory = Directory.CreateTempSubdirectory();

        try
        {
            var file = Path.Combine(directory.FullName, "materials.mqo");
            ImageC.CreateNew(16, 8).SaveToFile(Path.Combine(directory.FullName, "first.png"));
            ImageC.CreateNew(32, 64).SaveToFile(Path.Combine(directory.FullName, "last.png"));
            File.WriteAllText(file, """
                Metasequoia Document
                Format Text Ver 1.0
                Material 3 {
                    "First" tex("first.png")
                    "Plain" col(1 1 1 1)
                    "Last" tex("last.png")
                }
                Object "Faces" {
                    vertex 3 {
                        0 0 0
                        1 0 0
                        0 1 0
                    }
                    face 3 {
                        3 V(0 1 2) M(2) UV(0 0 1 0 0 1)
                        3 V(0 1 2) M(1)
                        3 V(0 1 2) M(0) UV(0 0 1 0 0 1)
                    }
                }
                Eof
                """);

            var settings = new IOGeometrySettings { ProcessUntexturedGeometry = true, PremultiplyUV = true, FlipUV_V = false };
            var importer = new MetasequoiaImporter(settings, path => new ImportedGeometryTexture(path));
            var model = importer.ImportFromFile(file);
            Assert.IsNotNull(model);
            var mesh = model.Meshes.Single();
            Assert.AreEqual(3, mesh.Submeshes.Count);
            CollectionAssert.AreEqual(new Vector2[]
            {
                Vector2.Zero, new(32, 0), new(0, 64),
                Vector2.Zero, Vector2.Zero, Vector2.Zero,
                Vector2.Zero, new(16, 0), new(0, 8)
            }, mesh.UV);
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
