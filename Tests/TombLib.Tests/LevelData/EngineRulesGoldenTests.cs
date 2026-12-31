using System.Collections;
using System.IO;
using System.Numerics;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.Wad;

namespace TombLib.Tests.LevelData;

/// <summary>
/// What the compilers, the pathfinding preview and the views answer about the engines, a line per question and a column per engine, as one golden table. The checks inside the compilers are asked
/// with small levels that are compiled for every engine. It holds what the code says, right or wrong, so a rule that moves to another place or gets another shape cannot change its answer unseen.
/// </summary>
/// <remarks>It is not run in parallel: a compile changes the working folder of the process.</remarks>
[TestClass]
[DoNotParallelize]
public partial class EngineRulesGoldenTests
{
    private const int Click = Level.FullClickHeight;

    private static readonly string s_goldens = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Tests", "LevelData", "Goldens");

    private static string s_pictureFolder = string.Empty;

    [ClassInitialize]
    public static void CreatePictureFolder(TestContext context)
        => s_pictureFolder = Directory.CreateTempSubdirectory().FullName;

    [ClassCleanup]
    public static void DeletePictureFolder()
        => Directory.Delete(s_pictureFolder, recursive: true);

    [TestMethod]
    public void WhatTheCompilersAndTheViewsAnswerAboutTheEngines_StaysAsItIs()
    {
        CatalogSetup.EnsureLoaded();

        var table = new EngineTable();
        var things = new ProbeLevel(AddThings);
        var plain = new ProbeLevel(AddPlainRooms);

        AskAboutOptions(table, plain);
        AskAboutRooms(table, things);
        AskAboutLights(table, things);
        AskAboutSectors(table, things);
        AskAboutTriggers(table, things);
        AskAboutObjects(table, things);
        AskAboutCameras(table, things);
        AskAboutProperties(table, things);
        AskAboutWarnings(table, things);
        AskAboutTextures(table);
        AskAboutSounds(table, plain);
        AskAboutLimits(table, plain);
        AskAboutEnemies(table);
        AskAboutViews(table);

        table.Verify(s_goldens, "EngineRules");
    }

    /// <summary>Adds a room for every thing that the compilers are asked about, so one compile for each engine answers most questions.</summary>
    /// <param name="builder">The builder of the level.</param>
    internal static void AddThings(LevelBuilder builder)
    {
        AddRooms(builder);
        AddLights(builder);
        AddSectors(builder);
        AddTriggers(builder);
        AddObjects(builder);
        AddCameras(builder);
    }

    private static LevelSettings SettingsOf(TRVersion.Game game, Action<LevelSettings>? change = null)
    {
        var settings = new LevelSettings { GameVersion = game };
        change?.Invoke(settings);
        return settings;
    }

    private static Room RoomNamed(Level level, string name)
        => level.ExistingRooms.Single(room => room.Name == name);

    private static Vector3 Center(int x, int z, int clicksUp = 0)
        => new((x + 0.5f) * Level.SectorSizeUnit, clicksUp * Click, (z + 0.5f) * Level.SectorSizeUnit);

    // Adds a room of one sector that touches no other room.
    private static RoomBuilder AddApart(LevelBuilder builder, string name)
    {
        int index = builder.Level.ExistingRooms.Count();
        return builder.AddRoom(name, 3, 3, new VectorInt3(index % 16 * 4, 0, index / 16 * 4));
    }

    private static object? Read(object owner, string field)
        => owner.GetType().GetField(field)?.GetValue(owner);

    private static object CompiledRoom(CompiledProbe probe, string name)
        => probe.Table<IDictionary>("_tempRooms")[RoomNamed(probe.Level, name)] ?? throw new InvalidOperationException($"The compiler has no room {name}.");

    private static int NumberOf(CompiledProbe probe, string name)
        => Convert.ToInt32(probe.Table<IDictionary>("_roomRemapping")[RoomNamed(probe.Level, name)]);

    /// <summary>A small level that is compiled once for each engine, on the first question about it. It is compiled in the fast mode, but for what that mode leaves out.</summary>
    private sealed class ProbeLevel(Action<LevelBuilder> shape, Action<Level>? change = null, Action<Level, string>? fillGameFolder = null)
    {
        private readonly Dictionary<TRVersion.Game, CompiledProbe> _compiled = [];

        /// <summary>Gets the level as the compiler of an engine left it.</summary>
        /// <param name="game">The engine.</param>
        public CompiledProbe For(TRVersion.Game game)
        {
            if (!_compiled.TryGetValue(game, out CompiledProbe? probe))
            {
                probe = Compile(game);
                _compiled.Add(game, probe);
            }

            return probe;
        }

        private CompiledProbe Compile(TRVersion.Game game)
        {
            Level level = CompileLevels.Build(shape, game);
            LevelCompiler? compiler = null;

            level.Settings.FastMode = true;
            change?.Invoke(level);

            CompiledLevel compiled = CompiledLevel.Compile(level, used =>
            {
                compiler = used;
                return string.Empty;
            }, folder => fillGameFolder?.Invoke(level, folder));

            return new CompiledProbe(level, compiler ?? throw new InvalidOperationException("The level was not compiled."), compiled);
        }
    }

    /// <summary>A compiled level with the compiler that made it, whose tables can still be read.</summary>
    /// <param name="Level">The level.</param>
    /// <param name="Compiler">The compiler.</param>
    /// <param name="Output">The file and the warnings.</param>
    private sealed record CompiledProbe(Level Level, LevelCompiler Compiler, CompiledLevel Output)
    {
        public T Table<T>(string field)
            => (T)CompilerStateText.RequiredField(Compiler, field);

        /// <summary>Gets what the compiler hands to TRX beside the level of the original game; nothing for the other engines.</summary>
        /// <param name="method">The method of the compiler that makes it.</param>
        public IReadOnlyList<object?> BesideTheLevel(string method)
            => Level.IsTRX ? CompilerStateText.Entries(CompilerStateText.Call(Compiler, method)) : [];
    }
}
