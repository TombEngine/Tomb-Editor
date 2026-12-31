using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.Wad;

namespace TestSupport;

/// <summary>
/// A level that has something of everything that a trigger can name: moveables, static meshes, cameras, sinks, flyby cameras, start positions of Lara, event sets, sounds, and a script folder with
/// the language file and a plugin of TRNG. The triggers themselves are left to the test, which gets every number of the flip effects, actions and conditions in families.
/// </summary>
/// <remarks>The names of the objects and rooms are part of what the lists of a trigger show, so a golden that holds those lists changes with this level.</remarks>
internal sealed class TriggerLevel : IDisposable
{
    /// <summary>The number of the plugin that the script of the level names. It has a flip effect, an action and a condition with the number 1 and a flip effect 2 whose extra value is a set of buttons.</summary>
    public const ushort PluginNumber = 3;

    private const uint SomeMoveable = 35;
    private const uint StartPosition = 406;
    private const int FamilySize = 10;

    // Numbers that no family has.
    private static readonly ushort[] s_unknownNumbers = [500, 1000, ushort.MaxValue];

    private static readonly string[] s_plugin =
    [
        "<START_TRIGGERWHAT_9_O>", "1:Plugin effect", "2:Plugin buttons", "<END>",
        "<START_TRIGGERWHAT_11_O>", "1:Plugin action", "<END>",
        "<START_TRIGGERTYPE_12_O>", "1:Plugin condition", "<END>",
        "<START_EFFECT_1_T>", "0:First timer", "4:Second timer", "<END>",
        "<START_EFFECT_1_E>", "#REPEAT#Extra #1#4", "<END>",
        "<START_EFFECT_2_T>", "#ROOMS_255#", "<END>",
        "<START_EFFECT_2_B>", "1:Button one", "32:Button six", "<END>",
        "<START_ACTION_1_O>", "#MOVEABLES#", "<END>",
        "<START_ACTION_1_E>", "1:Extra one", "3:Extra three", "<END>",
        "<START_CONDITION_1_O>", "#STATIC_LIST#", "<END>",
        "<START_CONDITION_1_E>", "2:Extra two", "<END>"
    ];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "te-trigger-level-" + Guid.NewGuid().ToString("N"));

    /// <summary>Creates a level of its own.</summary>
    /// <param name="engine">The engine of the level; a number that names none is allowed.</param>
    public TriggerLevel(TRVersion.Game engine)
        : this(new LevelBuilder(Enum.IsDefined(engine) ? engine : TRVersion.Game.TR1)) // A number that names no engine has no catalogs, so the level gets it when it is built.
    {
        Level.Settings.Wads.Add(InMemoryWad.Create(CreateWad()));

        foreach (Room room in Level.ExistingRooms)
            room.Rebuild(relight: false);

        Level.Settings.GameVersion = engine;
    }

    /// <summary>Adds the rooms and objects to a level that a test builds, which brings its own wad.</summary>
    /// <param name="builder">The builder of the level.</param>
    public TriggerLevel(LevelBuilder builder)
    {
        NgCatalogLoader.EnsureLoaded();

        RoomBuilder hall = builder.AddRoom("Hall", 12, 12);
        RoomBuilder annex = builder.AddRoom("Annex", 8, 8, new VectorInt3(20, 0, 0));

        Level = builder.Level;
        Hall = hall.Room;

        Moveable = hall.Add(new MoveableInstance { WadObjectId = new WadMoveableId(SomeMoveable), Position = Place(1) });
        _ = annex.Add(new MoveableInstance { WadObjectId = new WadMoveableId(StartPosition), Ocb = 3, Position = Place(1) });
        _ = annex.Add(new MoveableInstance { WadObjectId = new WadMoveableId(StartPosition), Ocb = 7, Position = Place(2) });
        Static = hall.Add(new StaticInstance { WadObjectId = new WadStaticId(1), Position = Place(3) });
        Camera = hall.Add(new CameraInstance { Position = Place(4) });
        Sink = hall.Add(new SinkInstance { Position = Place(5) });
        Flyby = annex.Add(new FlybyCameraInstance { Sequence = 2, Number = 0, Position = Place(3) });
        _ = annex.Add(new FlybyCameraInstance { Sequence = 2, Number = 1, Position = Place(4) });
        WithoutScriptId = annex.Add(new StaticInstance { WadObjectId = new WadStaticId(0), Position = Place(5) });

        uint number = 1;

        foreach (IHasScriptID instance in Level.ExistingRooms.SelectMany(static room => room.Objects).OfType<IHasScriptID>().Where(instance => instance != WithoutScriptId))
            instance.ScriptId = number++;

        Level.Settings.VolumeEventSets.Add(new VolumeEventSet { Name = "First volume set" });
        Level.Settings.VolumeEventSets.Add(new VolumeEventSet { Name = "A volume set" });
        Level.Settings.GlobalEventSets.Add(new GlobalEventSet { Name = "First global set" });
        WriteFiles();
    }

    /// <summary>Gets every family of the numbered triggers of TRNG and TR4, ten numbers each, and the numbers that no family has.</summary>
    public static IReadOnlyList<TriggerFamily> Families { get; } =
    [
        .. FamiliesOf("flip effects", TriggerType.Trigger, TriggerTargetType.FlipEffect, 420),
        .. FamiliesOf("actions", TriggerType.Trigger, TriggerTargetType.ActionNg, 100),
        .. FamiliesOf("conditions", TriggerType.ConditionNg, TriggerTargetType.ParameterNg, 100)
    ];

    /// <summary>Gets the level.</summary>
    public Level Level { get; }

    /// <summary>Gets the room that has free sectors for the triggers of a test.</summary>
    public Room Hall { get; }

    public MoveableInstance Moveable { get; }

    public StaticInstance Static { get; }

    /// <summary>Gets a static mesh that has no script ID yet.</summary>
    public StaticInstance WithoutScriptId { get; }

    public CameraInstance Camera { get; }

    public SinkInstance Sink { get; }

    public FlybyCameraInstance Flyby { get; }

    /// <summary>Gets something of every kind that a field of a trigger can hold, by its name.</summary>
    public IReadOnlyList<(string Name, ITriggerParameter? Parameter)> Things
        =>
        [
            ("nothing", null), ("number", new TriggerParameterUshort(7)), ("text", new TriggerParameterString("A volume set")), ("moveable", Moveable), ("static", Static), ("camera", Camera),
            ("sink", Sink), ("flyby", Flyby), ("room", Hall)
        ];

    /// <summary>Puts the plugin into a game folder, for a test that gives the level another one.</summary>
    /// <param name="game">The game folder.</param>
    public static void WritePlugin(string game)
    {
        _ = Directory.CreateDirectory(Path.Combine(game, "Plugins"));
        File.WriteAllLines(Path.Combine(game, "Plugins", "Plugin_Test.trg"), s_plugin);
    }

    /// <summary>Deletes the script folder.</summary>
    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    private static IEnumerable<TriggerFamily> FamiliesOf(string name, TriggerType type, TriggerTargetType targetType, int end)
    {
        for (int start = 0; start < end; start += FamilySize)
            yield return new TriggerFamily($"{name} {start} to {start + FamilySize - 1}", type, targetType, [.. Enumerable.Range(start, FamilySize).Select(static number => (ushort)number)]);

        yield return new TriggerFamily($"{name} that nobody knows", type, targetType, s_unknownNumbers);
    }

    private static Vector3 Place(int sector)
        => new((sector + 0.5f) * Level.SectorSizeUnit, 0.0f, 1.5f * Level.SectorSizeUnit);

    private static Wad2 CreateWad()
    {
        var wad = new Wad2 { GameVersion = TRVersion.Game.TR4 };

        foreach (uint id in new uint[] { 0, SomeMoveable, StartPosition })
            wad.Moveables.Add(new WadMoveableId(id), new WadMoveable(new WadMoveableId(id)));

        foreach (uint id in new uint[] { 0, 1 })
            wad.Statics.Add(new WadStaticId(id), new WadStatic(new WadStaticId(id)));

        return wad;
    }

    private void WriteFiles()
    {
        string game = Path.Combine(_folder, "Game");
        string script = Path.Combine(_folder, "Script");
        string catalog = Path.Combine(_folder, "sounds.xml");

        WritePlugin(game);
        _ = Directory.CreateDirectory(script);

        File.WriteAllLines(Path.Combine(script, "Script.txt"), ["[Options]", $"Plugin= {PluginNumber}, Plugin_Test"]);
        File.WriteAllLines(Path.Combine(script, "english.txt"),
        [
            "[Strings]", "New Game", "Load Game", "[PSXStrings]", "Button A", "[PCStrings]", "Key A", "Key B", "[ExtraNG]", "0: Extra zero", "", "1: Extra one"
        ]);

        _ = WadSounds.SaveToXml(catalog, new WadSounds([new WadSoundInfo(3) { Name = "SOUND_LOW" }, new WadSoundInfo(300) { Name = "SOUND_HIGH" }]));

        Level.Settings.LevelFilePath = Path.Combine(_folder, "level.prj2");
        Level.Settings.GameDirectory = game;
        Level.Settings.ScriptDirectory = script;
        Level.Settings.SoundCatalogs.Add(new ReferencedSoundCatalog(Level.Settings, catalog));
    }
}

/// <summary>Ten flip effects, actions or conditions that follow each other.</summary>
/// <param name="Name">The name with the numbers.</param>
/// <param name="Type">The type of their triggers.</param>
/// <param name="TargetType">The target type of their triggers.</param>
/// <param name="Numbers">The numbers.</param>
internal sealed record TriggerFamily(string Name, TriggerType Type, TriggerTargetType TargetType, IReadOnlyList<ushort> Numbers)
{
    /// <summary>Gets a value indicating whether the number is the target of the trigger, as with flip effects; actions and conditions have it in the timer.</summary>
    public bool IsNumberInTarget
        => TargetType == TriggerTargetType.FlipEffect;

    /// <inheritdoc/>
    public override string ToString()
        => Name;
}
