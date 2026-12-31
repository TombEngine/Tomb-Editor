using System.IO;
using TestSupport;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// A 3D file whose picture is larger than a texture page of the engine: each face fits on a page, but the whole picture does not, so it cannot be the area that the faces share.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class UvMappedImportTests
{
    private const uint Slot = 7;

    private string _folder = string.Empty;

    [TestInitialize]
    public void WriteFile()
    {
        _folder = Directory.CreateTempSubdirectory("UvMappedImportTests").FullName;

        TexturePictures.ColoredTiles(1024, 256, 64, seed: 5).SaveToFile(Path.Combine(_folder, "dawn.png"));
        File.WriteAllText(Path.Combine(_folder, "dawn.mtl"), "newmtl dawn\nmap_Kd dawn.png\n");
        File.WriteAllText(Path.Combine(_folder, "dawn.obj"), """
            mtllib dawn.mtl
            o dawn
            v 0 0 0
            v 1 0 0
            v 1 1 0
            v 0 1 0
            v 2 0 0
            v 2 1 0
            vt 0.05 0.1
            vt 0.2 0.1
            vt 0.2 0.9
            vt 0.05 0.9
            vt 0.6 0.1
            vt 0.75 0.1
            vt 0.75 0.9
            vt 0.6 0.9
            usemtl dawn
            f 1/1 2/2 3/3 4/4
            f 2/5 5/6 6/7 3/8

            """);
    }

    [TestCleanup]
    public void DeleteFolder()
        => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    [DataRow(TRVersion.Game.TR1)]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TombEngine)]
    public void AMeshWithAWidePictureCompilesWithoutWarningsAboutTextures(TRVersion.Game version)
    {
        var settings = new IOGeometrySettings { Scale = 1024.0f };
        WadMesh mesh = WadMeshImporter.ImportMerged(Path.Combine(_folder, "dawn.obj"), settings, default, EngineSpec.Of(version).Wads.UvMappedPageSize)
            ?? throw new InvalidOperationException("The file was not read.");

        Level level = CompileLevels.Build("Steps", version);
        var wad = new Wad2 { GameVersion = version };

        wad.Add(new WadStaticId(Slot), new WadStatic(new WadStaticId(Slot)) { Mesh = mesh });
        level.Settings.Wads.Add(InMemoryWad.Create(wad));
        level.ExistingRooms[0].AddObject(level, new StaticInstance { WadObjectId = new WadStaticId(Slot) });

        CompiledLevel compiled = CompiledLevel.Compile(level, static _ => string.Empty);

        Assert.AreEqual(2, mesh.Polys.Count);
        Assert.AreEqual(string.Empty, string.Join('\n', compiled.Warnings.Where(static warning => warning.StartsWith("Texture", StringComparison.Ordinal))));
    }
}
