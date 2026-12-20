using TestSupport;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.Tests.Wad;

[TestClass]
public sealed class Wad2ExternalTextureTests
{
    private string _root = string.Empty;

    [TestInitialize]
    public void CreateFolder()
    {
        _root = Path.Combine(Path.GetTempPath(), "Wad2ExternalTexture-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    [TestCleanup]
    public void DeleteFolder()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }

    [TestMethod]
    public void AProjectThatIsMovedTwice_StillFindsItsTextureByTheRelativePath()
    {
        var first = Path.Combine(_root, "First");
        CreateProject(first);

        var second = Path.Combine(_root, "Second");
        Directory.Move(first, second);
        var wad = Load(second);
        Assert.AreEqual(TexturePath(second), Texture(wad).Image.FileName);
        Wad2Writer.SaveToFile(wad, WadPath(second));

        var third = Path.Combine(_root, "Third");
        Directory.Move(second, third);
        wad = Load(third);

        Assert.AreEqual(TexturePath(third), Texture(wad).Image.FileName);
        Assert.AreEqual(TexturePath(third), Texture(wad).AbsolutePath);
    }

    [TestMethod]
    public void AMissingTexture_UsesTheStoredCopy_AndKeepsItsLinkThroughASave()
    {
        var project = Path.Combine(_root, "Project");
        var stored = CreateProject(project);
        var texturePath = TexturePath(project);
        File.Move(texturePath, texturePath + ".away");

        var wad = Load(project);
        Assert.AreEqual(stored, Texture(wad).Hash);
        Assert.AreEqual(texturePath, Texture(wad).Image.FileName);
        Wad2Writer.SaveToFile(wad, WadPath(project));

        var replacement = WadFixture.StripeTexture(16, 16);
        replacement.Image.SaveToFile(texturePath);
        wad = Load(project);

        Assert.AreEqual(replacement.Hash, Texture(wad).Hash);
        Assert.AreEqual(texturePath, Texture(wad).Image.FileName);
    }

    [TestMethod]
    public void ATextureMovedNextToTheWad_IsFoundThereAndLinkedThereOnSave()
    {
        var project = Path.Combine(_root, "Project");
        CreateProject(project);
        var besideWad = Path.Combine(project, "Wads", "texture.png");
        File.Move(TexturePath(project), besideWad);
        Directory.Delete(Path.Combine(project, "Textures"));

        var wad = Load(project);
        Assert.AreEqual(besideWad, Texture(wad).Image.FileName);
        Wad2Writer.SaveToFile(wad, WadPath(project));

        Directory.Move(project, project + " moved");
        wad = Load(project + " moved");

        Assert.AreEqual(Path.Combine(project + " moved", "Wads", "texture.png"), Texture(wad).Image.FileName);
    }

    private static string WadPath(string project) => Path.Combine(project, "Wads", "test.wad2");

    private static string TexturePath(string project) => Path.Combine(project, "Textures", "texture.png");

    private static Wad2 Load(string project) => Wad2Loader.LoadFromFile(WadPath(project), withSounds: false);

    private static WadTexture Texture(Wad2 wad) => wad.MeshTexturesUnique.Single();

    /// <summary>Writes a project with a wad in "Wads" whose static uses an external texture in "Textures".</summary>
    /// <returns>The hash of the texture.</returns>
    private static Hash CreateProject(string project)
    {
        Directory.CreateDirectory(Path.Combine(project, "Wads"));
        Directory.CreateDirectory(Path.Combine(project, "Textures"));

        var texturePath = TexturePath(project);
        WadFixture.CheckerTexture(16, 16).Image.SaveToFile(texturePath);
        var image = ImageC.FromFile(texturePath);
        var texture = new WadTexture(image) { AbsolutePath = texturePath };

        var wad = new Wad2 { GameVersion = TRVersion.Game.TombEngine };
        wad.Statics.Add(new WadStaticId(1), WadFixture.Static(1, texture, WadMeshLightingType.Normals));
        Wad2Writer.SaveToFile(wad, WadPath(project));
        return texture.Hash;
    }
}
