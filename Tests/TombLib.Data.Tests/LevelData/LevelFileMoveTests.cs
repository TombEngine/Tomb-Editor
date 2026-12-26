using TombLib.LevelData;

namespace TombLib.Data.Tests.LevelData;

/// <summary>
/// A level that gets a file in another folder keeps the files that it found: only the paths that would lose their file are rewritten, and what a person typed stays.
/// </summary>
[TestClass]
public sealed class LevelFileMoveTests
{
    private string _folder = string.Empty;

    private string OldFile => Path.Combine(_folder, "old", "a.prj2");

    private string NewFile => Path.Combine(_folder, "new", "b.prj2");

    [TestInitialize]
    public void CreateFolders()
    {
        _folder = Directory.CreateTempSubdirectory("te-move-").FullName;
        Directory.CreateDirectory(Path.Combine(_folder, "old"));
        Directory.CreateDirectory(Path.Combine(_folder, "new"));
    }

    [TestCleanup]
    public void DeleteFolders()
        => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void EveryKindOfFileIsStillFoundFromTheNewFolder()
    {
        string wad = Create("old/objects.wad2");
        string texture = Create("old/texture.png");
        string bump = Create("old/bump.png");
        string catalog = Create("old/sounds.xml");
        string model = Create("old/model.obj");
        string font = Create("old/font.pc");
        string sky = Create("old/sky.raw");
        string sprites = Create("old/sprites.pc");
        string lua = Create("old/level.lua");
        string sample = Create("old/samples/a.wav");

        LevelSettings settings = CreateSettings();

        settings.Wads.Add(new ReferencedWad(settings, Relative("objects.wad2")));
        settings.Textures.Add(new LevelTexture(settings, Relative("texture.png")) { BumpPath = Relative("bump.png") });
        settings.SoundCatalogs.Add(new ReferencedSoundCatalog(settings, Relative("sounds.xml")));
        settings.WadSoundPaths.Add(new WadSoundPath(Relative("samples")));
        settings.FontTextureFilePath = Relative("font.pc");
        settings.SkyTextureFilePath = Relative("sky.raw");
        settings.Tr5ExtraSpritesFilePath = Relative("sprites.pc");
        settings.TenLuaScriptFile = Relative("level.lua");

        var geometry = new ImportedGeometry();
        settings.ImportedGeometryUpdate(geometry, ImportedGeometryInfo.Default with { Path = Relative("model.obj") });
        settings.ImportedGeometries.Add(geometry);

        LevelFileMove move = LevelFileMove.Apply(settings, NewFile);

        Assert.AreEqual(NewFile, settings.LevelFilePath);
        AssertRelativeTo(settings, wad, settings.Wads[0].Path);
        AssertRelativeTo(settings, texture, settings.Textures[0].Path);
        AssertRelativeTo(settings, bump, settings.Textures[0].BumpPath);
        AssertRelativeTo(settings, catalog, settings.SoundCatalogs[0].Path);
        AssertRelativeTo(settings, model, geometry.Info.Path);
        AssertRelativeTo(settings, font, settings.FontTextureFilePath);
        AssertRelativeTo(settings, sky, settings.SkyTextureFilePath);
        AssertRelativeTo(settings, sprites, settings.Tr5ExtraSpritesFilePath);
        AssertRelativeTo(settings, lua, settings.TenLuaScriptFile);
        AssertRelativeTo(settings, Path.GetDirectoryName(sample), settings.WadSoundPaths[^1].Path);
        Assert.AreEqual(10, move.Files.Count);
    }

    [TestMethod]
    public void AFileThatIsAlsoInTheNewFolderIsTheOneOfTheNewFolder()
    {
        Create("old/objects.wad2");
        string copy = Create("new/objects.wad2");

        LevelSettings settings = CreateSettings();
        settings.Wads.Add(new ReferencedWad(settings, Relative("objects.wad2")));

        LevelFileMove move = LevelFileMove.Apply(settings, NewFile);

        Assert.AreEqual(Relative("objects.wad2"), settings.Wads[0].Path);
        Assert.AreEqual(copy, settings.MakeAbsolute(settings.Wads[0].Path));
        Assert.AreEqual(0, move.Files.Count);
    }

    [TestMethod]
    public void AMissingFileAndAFullPathStayAsTheyAre()
    {
        string wad = Create("old/objects.wad2");

        LevelSettings settings = CreateSettings();
        settings.Wads.Add(new ReferencedWad(settings, Relative("missing.wad2")));
        settings.Wads.Add(new ReferencedWad(settings, wad));

        LevelFileMove move = LevelFileMove.Apply(settings, NewFile);

        Assert.AreEqual(Relative("missing.wad2"), settings.Wads[0].Path);
        Assert.AreEqual(wad, settings.Wads[1].Path);
        Assert.AreEqual(0, move.Files.Count);
    }

    [TestMethod]
    public void AnotherNameInTheSameFolderChangesNothing()
    {
        Create("old/objects.wad2");

        LevelSettings settings = CreateSettings();
        settings.Wads.Add(new ReferencedWad(settings, Relative("objects.wad2")));

        LevelFileMove move = LevelFileMove.Apply(settings, Path.Combine(_folder, "old", "b.prj2"));

        Assert.AreEqual(Relative("objects.wad2"), settings.Wads[0].Path);
        Assert.AreEqual(0, move.Files.Count);
    }

    [TestMethod]
    public void TheGameGoesWithTheLevel_AndSoDoesWhatIsFoundOverIt()
    {
        string executable = Create("old/game/tomb4.exe");
        string script = Create("old/game/script.txt");
        Directory.CreateDirectory(Path.Combine(_folder, "old", "game", "data"));

        LevelSettings settings = CreateSettings();
        settings.GameDirectory = Relative("game");
        settings.GameExecutableFilePath = Variable(VariableType.GameDirectory, "tomb4.exe");
        settings.ScriptDirectory = Variable(VariableType.GameDirectory, "scripts");
        settings.GameLevelFilePath = Variable(VariableType.GameDirectory, "data", LevelSettings.VariableCreate(VariableType.LevelName) + ".tr4");
        settings.TenLuaScriptFile = Variable(VariableType.GameDirectory, "script.txt");

        LevelFileMove.Apply(settings, NewFile);

        Assert.AreEqual(Path.GetDirectoryName(executable), settings.MakeAbsolute(settings.GameDirectory));
        Assert.AreEqual(executable, settings.MakeAbsolute(settings.GameExecutableFilePath));
        Assert.AreEqual(script, settings.MakeAbsolute(settings.TenLuaScriptFile));
        Assert.AreEqual(Path.Combine(_folder, "old", "game", "data", "b.tr4"), settings.MakeAbsolute(settings.GameLevelFilePath));
        Assert.AreEqual(Variable(VariableType.GameDirectory, "tomb4.exe"), settings.GameExecutableFilePath, "A path over the game folder follows it and stays.");
    }

    [TestMethod]
    public void TheCompiledLevelBesideTheLevelStaysBesideIt()
    {
        LevelSettings settings = CreateSettings();
        settings.GameLevelFilePath = Relative("b.tr4");

        LevelFileMove.Apply(settings, NewFile);

        Assert.AreEqual(Relative("b.tr4"), settings.GameLevelFilePath);
    }

    [TestMethod]
    public void AFolderOfSamplesIsFoundOnlyWhereTheSamplesAre()
    {
        Create("old/a.wav");

        LevelSettings settings = CreateSettings();
        settings.WadSoundPaths.Clear();
        settings.WadSoundPaths.Add(new WadSoundPath(LevelSettings.VariableCreate(VariableType.LevelDirectory)));

        LevelFileMove.Apply(settings, NewFile);

        Assert.AreEqual(Path.Combine(_folder, "old"), settings.MakeAbsolute(settings.WadSoundPaths[0].Path));
    }

    [TestMethod]
    public void TheFirstFileMakesThePathsRelativeThatTheEditorWouldHaveMadeRelative()
    {
        string wad = Create("old/objects.wad2");
        string typed = Create("old/typed.wad2");
        var settings = new LevelSettings();

        // The level settings window works on a copy.
        LevelSettings copy = settings.Clone();
        copy.Wads.Add(new ReferencedWad(copy, copy.MakeRelative(wad, VariableType.LevelDirectory)));
        copy.Wads.Add(new ReferencedWad(copy, typed));
        settings = copy.Clone();

        LevelFileMove.Apply(settings, NewFile);

        AssertRelativeTo(settings, wad, settings.Wads[0].Path);
        Assert.AreEqual(typed, settings.Wads[1].Path);
    }

    [TestMethod]
    public void ARevertedMoveGivesTheOldPathsBack()
    {
        Create("old/objects.wad2");

        LevelSettings settings = CreateSettings();
        settings.Wads.Add(new ReferencedWad(settings, Relative("objects.wad2")));

        LevelFileMove.Apply(settings, NewFile).Revert();

        Assert.AreEqual(OldFile, settings.LevelFilePath);
        Assert.AreEqual(Relative("objects.wad2"), settings.Wads[0].Path);
    }

    [TestMethod]
    public void AnotherGameIsNotReplacedByTheOldOne_AndTheFilesOfTheOldGameAreKept()
    {
        Create("old/game/tomb4.exe");
        string wad = Create("old/game/objects.wad2");
        string otherGame = Path.Combine(_folder, "other");

        LevelSettings settings = CreateSettings();
        settings.GameDirectory = Relative("game");
        settings.ScriptDirectory = Relative("game");

        // The program of the new game has the same path, and it does not exist yet.
        string executable = Variable(VariableType.GameDirectory, "tomb4.exe");
        settings.GameExecutableFilePath = executable;

        settings.Wads.Add(new ReferencedWad(settings, Variable(VariableType.GameDirectory, "objects.wad2")));

        LevelFileMove move = LevelFileMove.Apply(settings, NewFile, changed =>
        {
            changed.GameDirectory = otherGame;
            changed.ScriptDirectory = Path.Combine(otherGame, "scripts");
        });

        Assert.AreEqual(otherGame, settings.GameDirectory);
        Assert.AreEqual(Path.Combine(otherGame, "scripts"), settings.ScriptDirectory);
        Assert.AreEqual(executable, settings.GameExecutableFilePath);
        AssertRelativeTo(settings, wad, settings.Wads[0].Path);
        CollectionAssert.AreEqual(new[] { wad }, move.Files.ToArray());
    }

    [TestMethod]
    public void TheScriptOfTheLevelIsTheOneOfTheNewGame_UnlessItLiesBesideTheLevel()
    {
        Create("old/game/Scripts/b.lua");
        string ownScript = Create("old/own.lua");
        string otherGame = Path.Combine(_folder, "other");

        void ChangeGame(LevelSettings changed)
        {
            changed.GameDirectory = otherGame;
            changed.ScriptDirectory = Path.Combine(otherGame, "Scripts");
        }

        LevelSettings settings = CreateSettings();
        settings.GameDirectory = Relative("game");
        settings.ScriptDirectory = Variable(VariableType.GameDirectory, "Scripts");

        // The script of the new game does not exist yet: it is made when the level is registered there.
        string script = settings.TenLuaScriptFile;
        LevelFileMove move = LevelFileMove.Apply(settings, NewFile, ChangeGame);

        Assert.AreEqual(script, settings.TenLuaScriptFile);
        Assert.AreEqual(Path.Combine(otherGame, "Scripts", "b.lua"), settings.MakeAbsolute(settings.TenLuaScriptFile));
        Assert.AreEqual(0, move.Files.Count);

        settings = CreateSettings();
        settings.GameDirectory = Relative("game");
        settings.TenLuaScriptFile = Relative("own.lua");
        LevelFileMove.Apply(settings, NewFile, ChangeGame);

        AssertRelativeTo(settings, ownScript, settings.TenLuaScriptFile);
    }

    private static string Variable(VariableType variable, params string[] parts)
        => Path.Combine([LevelSettings.VariableCreate(variable), .. parts]);

    private static string Relative(string name)
        => Variable(VariableType.LevelDirectory, name);

    private static void AssertRelativeTo(LevelSettings settings, string? expected, string? path)
    {
        Assert.AreEqual(expected, settings.MakeAbsolute(path));
        StringAssert.StartsWith(path, LevelSettings.VariableCreate(VariableType.LevelDirectory));
    }

    private string Create(string file)
    {
        string path = Path.Combine(_folder, Path.Combine(file.Split('/')));

        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? string.Empty);
        File.WriteAllText(path, "x");

        return path;
    }

    // The paths of the defaults do not lead anywhere in a test.
    private LevelSettings CreateSettings()
        => new() { LevelFilePath = OldFile };
}
