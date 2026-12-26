using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.Architecture;

/// <summary>
/// A guard over the places that compare the game version for themselves (<see cref="EngineComparisonScan"/>). What an engine can do is answered by its spec, and only the places named here compare.
/// </summary>
[TestClass]
public sealed class EngineComparisonRatchetTests
{
    // The specs of the engines, which answer for the version, and the readers and writers of a file format, which are laid out per version. The compilers hold formats and rules in the
    // same files, so only the files that say nothing but how a level file is laid out are left out:
    // - ClassicFileFormat.cs has the differences between the files of the classic games, one entry for each file. Three of its answers also record how the engine behaves when it reads the value:
    //   CompensatesTextureAdjustment, HasNoMovementFlagInRoomVertices, and the light of a static mesh in TR5 (SecondStaticMeshLight). They only decide what is written, so they stay with the file.
    // - LevelCompilerClassicTR.WriteLevel.cs is the one place that chooses which writer runs.
    // - NgHeaderVersion.cs has the version number that the header of a TRNG file gets.
    private static readonly string[] s_exempt =
    [
        "TombLib/TombLib.Compilers/LevelData/Compilers/ClassicFileFormat.cs",
        "TombLib/TombLib.Compilers/LevelData/Compilers/LevelCompilerClassicTR.WriteLevel.cs",
        "TombLib/TombLib.Compilers/LevelData/Compilers/NgHeaderVersion.cs",
        "TombLib/TombLib.Data/LevelData/Engines/",
        "TombLib/TombLib.Data/LevelData/IO/",
        "TombLib/TombLib.Data/Wad/Tr4Wad/",
        "TombLib/TombLib.Data/Wad/TrLevels/",
        "TombLib/TombLib.Data/Wad/Wad2Loader.cs",
        "TombLib/TombLib.Data/Wad/Wad2Writer.cs"
    ];

    // The comparisons that stay in files with other code: they ask nothing that an engine can or cannot do. Each file has exactly this many.
    private static readonly (string File, int Count, string Reason)[] s_staying =
    [
        ("TombEditor/Commands/EnemyPathfinding/PathfindingServices.cs", 1, "The note that names the generator of the boxes, of which there are two."),
        ("TombEditor/Commands/Placeables/ObjectHandbook.cs", 3, "The chapters of the object handbook that an engine has, and that the chapter of the TRX engines gives its slots by game."),
        ("TombEditor/Commands/LevelSetup/LevelSetupServices.cs", 4, "The engine that a level gets from its wads."),
        ("TombEditor.Core/LevelBuild/LevelCompilation.cs", 1, "The choice of the compiler."),
        ("TombEditor/LevelResources/LevelWadFiles.cs", 4, "The engine that a level gets from its wads."),
        ("TombEditor/TombLauncher.cs", 4, "How each engine is started."),
        ("TombLib/TombLib.Compilers/LevelData/Compilers/CompilerChoice.cs", 1, "The choice of the compiler whose light and animated textures are shown in a view."),
        ("TombLib/TombLib.Compilers/LevelData/Compilers/Pathfinding/PathfindingRules.cs", 1, "The choice of the generator of the boxes."),
        ("TombLib/TombLib.Compilers/LevelData/Compilers/Pathfinding/Preview/EnemyZoneNotes.cs", 1, "How far the enemies of TR1 drop, which nothing but the text of a note needs."),
        ("TombLib/TombLib.Data/LevelData/Analysis/WadValidation/WadAnimationChecks.cs", 1, "The words that a key frame takes in the level file of TR1, which the check measures as the compiler writes them."),
        ("TombLib/TombLib.Data/LevelData/Enumerations.cs", 8, "The groups that the engines belong to: Native, IsNG and IsTRX."),
        ("TombLib/TombLib.Data/LevelData/Level.cs", 3, "The same groups, asked of a level."),
        ("TombLib/TombLib.Data/LevelData/LevelSettings.cs", 1, "The path of the executable of Tomb Engine that is brought up to date when an older level is opened."),
        ("TombLib/TombLib.Data/LuaProperties/LuaPropertyCatalog.cs", 7, "The folder that the property catalogs of each game are read from. The file is in a library below the specs."),
        ("TombLib/TombLib.Data/Wad/Catalog/TrCatalog.cs", 7, "The sound map size of a level file that is read, the sounds of a wad that is converted to Tomb Engine, the catalogs of the older games that names and limits are looked up in, and which catalogs are only variants of another. The file is in a library below the specs.")
    ];

    [TestMethod]
    public void OnlyTheNamedPlacesCompareTheGameVersion()
    {
        SortedDictionary<string, List<string>> places = EngineComparisonScan.FindByProject(static file => s_exempt.Any(exempt => file.StartsWith(exempt, StringComparison.Ordinal)));
        var problems = new List<string>();

        foreach ((string project, List<string> found) in places)
        {
            string[] others = [.. found.Where(static place => !s_staying.Any(staying => IsIn(staying.File, place)))];

            if (others.Length > 0)
                problems.Add($"{project} compares the game version. Ask the spec of the engine (EngineSpec, or LevelSettings.Engine) by the name of the question, and add the question there when it is new. The places are:\n{string.Join("\n", others)}");
        }

        foreach ((string file, int expected, string reason) in s_staying)
        {
            string[] found = [.. places.Values.SelectMany(static project => project).Where(place => IsIn(file, place))];

            if (found.Length != expected)
                problems.Add($"{file} compares the game version in {found.Length} places and not in {expected}. Only these may stay there: {reason} The places are:\n{string.Join("\n", found)}");
        }

        Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
    }

    private static bool IsIn(string file, string place)
        => place.StartsWith(file + ":", StringComparison.Ordinal);
}
