using Microsoft.Extensions.DependencyInjection;
using System.IO;
using System.Reflection;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.WPF.Services;
using WadTool.Commands;
using WadTool.Features.Dialogs.NewWad2;
using WadTool.Features.Dialogs.SelectSlot;
using WadTool.Features.Main;
using WadTool.Operations;

namespace WadTool.Tests.Characterization.EngineAnswers;

/// <summary>
/// What WadTool answers for a wad of each engine: what its editors offer, hide or disable, and which commands run and which are refused. The answers are the ones of the code, also where two places
/// disagree; each place has a line of its own then.
/// </summary>
/// <remarks>The golden is <c>Characterization/Goldens/EngineAnswers.txt</c>; see <see cref="EngineTable"/> for its form and how it is written again.</remarks>
[TestClass]
[DoNotParallelize]
public sealed partial class EngineAnswersTests
{
    // More slots than any engine has moveables.
    private const uint SlotCount = 1200;

    private static readonly WadObjectIdArgument s_moveable = new(WadObjectIdArgument.Moveable, WadFixture.RichMoveableId);
    private static readonly WadObjectIdArgument s_static = new(WadObjectIdArgument.Static, 5);

    [TestMethod]
    [Timeout(300_000)]
    public void WadToolAnswersEveryEngineQuestionAsTheTableSays()
    {
        CatalogSetup.EnsureLoaded();

        var table = new EngineTable();

        StaUiThread.Run(() =>
        {
            using var bench = new WadBench();

            AskAboutFiles(table, bench);
            AskAboutSlots(table, bench);
            AskAboutAnimations(table, bench);
            AskAboutMeshes(table, bench);
            AskAboutObjects(table, bench);
        });

        table.Verify(Path.Combine(Golden.RepositoryRoot, "Tests", "WadTool.Tests", "Characterization", "Goldens", "Engines"), "EngineAnswers");
    }

    private static void AskAboutFiles(EngineTable table, WadBench bench)
    {
        table.Section("New and converted wads");

        table.Ask("new wad window: offers the engine", static engine => new NewWad2WindowViewModel(new LocalizationService()).GameVersions.Contains(engine));
        table.Ask("new wad window: the engine that is chosen at first", static engine => new NewWad2WindowViewModel(new LocalizationService()).SelectedGameVersion);

        table.Ask("wad.new", engine =>
        {
            _ = bench.Open(TRVersion.Game.TR4);

            return bench.Command(WadToolCommandIds.WadNew, new NewWadArguments(engine.ToString(), true));
        });

        table.Ask("wad.info: the engine of the wad", engine => bench.Open(engine).Result(WadToolCommandIds.WadInfo, new WadAreaArguments(), static result => result.GetProperty("gameVersion").GetString()));
        table.Ask("wad.convertToTombEngine", engine => bench.Open(engine).Command(WadToolCommandIds.WadConvertToTombEngine, new ConvertWadArguments(true)));

        table.Ask("wad.convertToTombEngine: the slots of the converted wad", engine => bench.Open(engine, WithLara).Result(WadToolCommandIds.WadConvertToTombEngine, new ConvertWadArguments(true),
            _ => bench.Wad.Moveables.Keys.Select(static id => "moveable " + id.TypeId).Concat(bench.Wad.SpriteSequences.Keys.Select(static id => "sprites " + id.TypeId))));

        table.Ask("wad.validate: the problems of the wad", engine => bench.Open(engine, Break).Result(WadToolCommandIds.WadValidate, new ValidateWadArguments(),
            static result => result.GetProperty("problems").EnumerateArray().Select(static problem => problem.GetProperty("kind").ToString()).Distinct()));
    }

    private static void AskAboutSlots(EngineTable table, WadBench bench)
    {
        table.Section("Slots, and copies between wads");

        foreach ((string kind, IWadObjectId id) in new (string, IWadObjectId)[] { ("moveables", WadMoveableId.Lara), ("statics", new WadStaticId(0)), ("sprite sequences", new WadSpriteSequenceId(0)) })
        {
            table.Ask($"slot window: the number of {kind} to choose from in an empty wad",
                engine => new SelectSlotWindowViewModel(new Wad2 { GameVersion = engine }, id, localizationService: new LocalizationService()).Slots.Count);

            table.Ask($"slot window: the first of the {kind}",
                engine => new SelectSlotWindowViewModel(new Wad2 { GameVersion = engine }, id, localizationService: new LocalizationService()).Slots.FirstOrDefault()?.DisplayName);
        }

        foreach (TRVersion.Game destination in new[] { TRVersion.Game.TR4, TRVersion.Game.TombEngine })
        {
            table.Ask($"copy window, to a wad of {destination}: the number of moveables that it asks a slot for", engine =>
            {
                Wad2 source = WithEveryMoveable(engine);
                var target = new Wad2 { GameVersion = destination };

                return source.Moveables.Keys.Count(id => CopyQuestions.AskSlots(source, target, [id], false, new TestWadToolDialogs()) is null);
            });

            table.Ask($"copy window, to a wad of {destination}: the number of moveables that get another slot", engine =>
            {
                Wad2 source = WithEveryMoveable(engine);
                var target = new Wad2 { GameVersion = destination };

                return source.Moveables.Keys.Count(id => CopyQuestions.AskSlots(source, target, [id], false, new TestWadToolDialogs()) is [{ } request] && !request.From.Equals(request.To));
            });

            table.Ask($"object.copy, to a wad of {destination}: the number of moveables that need a slot from the caller", engine =>
            {
                Wad2 source = WithEveryMoveable(engine);

                return source.Moveables.Keys.Count(id => PlannedSlot(source, destination, id) is null);
            });

            table.Ask($"object.copy, to a wad of {destination}: the number of moveables that get another slot", engine =>
            {
                Wad2 source = WithEveryMoveable(engine);

                return source.Moveables.Keys.Count(id => PlannedSlot(source, destination, id) is { } slot && !slot.Equals(id));
            });

            table.Ask($"object.copy, to a wad of {destination}: the reference wad is used", engine =>
            {
                Wad2 source = WithEveryMoveable(engine);

                return WadObjectCopy.Plan(source, new Wad2 { GameVersion = destination }, [new CopyRequest(WadMoveableId.Lara, null)], false, false, string.Empty).ReferenceWad is not null;
            });

            table.Ask($"object.copy of the moveable 35, to a wad of {destination}", engine =>
            {
                _ = bench.Open(destination, static wad => wad.Moveables.Clear());
                bench.Host.Wads.Source = WadBench.NewWad(engine);

                return bench.Command(WadToolCommandIds.ObjectCopy, new CopyObjectsArguments([new CopyObjectItem(s_moveable)]));
            });
        }
    }

    // The slot that the command chooses, or nothing when the caller has to give it.
    private static IWadObjectId? PlannedSlot(Wad2 source, TRVersion.Game destination, IWadObjectId id)
    {
        try
        {
            return WadObjectCopy.Plan(source, new Wad2 { GameVersion = destination }, [new CopyRequest(id, null)], false, false, string.Empty).Items[0].To;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static Wad2 WithEveryMoveable(TRVersion.Game engine)
    {
        var wad = new Wad2 { GameVersion = engine };

        for (uint slot = 0; slot < SlotCount; slot++)
            wad.Add(new WadMoveableId(slot), new WadMoveable(new WadMoveableId(slot)));

        return wad;
    }

    private static void WithLara(Wad2 wad)
        => wad.Add(WadMoveableId.Lara, WadFixture.RichMoveable(0, WadFixture.GradientTexture(64, 64), WadFixture.GradientTexture(32, 32)));

    // One fault of each kind that the engines see in their own way: commands, blend modes, slots without a name.
    private static void Break(Wad2 wad)
    {
        WadMoveable moveable = wad.Moveables[new WadMoveableId(WadFixture.RichMoveableId)];
        WadPolygon face = moveable.Bones[0].Mesh.Polys[0];

        moveable.Animations[0].AnimCommands.Add(new WadAnimCommand { Type = WadAnimCommandType.DisableInterpolation });
        moveable.Animations[0].AnimCommands.Add(new WadAnimCommand { Type = WadAnimCommandType.PlaySound, Parameter3 = (short)WadSoundEnvironmentType.Quicksand });
        face.Texture.BlendMode = TombLib.Utils.BlendMode.Screen;
        moveable.Bones[0].Mesh.Polys[0] = face;
        wad.Add(new WadMoveableId(SlotCount - 1), new WadMoveable(new WadMoveableId(SlotCount - 1)));
        wad.Add(new WadStaticId(SlotCount - 1), new WadStatic(new WadStaticId(SlotCount - 1)));
    }

    // A panel makes its model together with the graphics device, which a test does not have.
    private static void SetField(object owner, string field, object value)
        => (owner.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new MissingFieldException(owner.GetType().FullName, field)).SetValue(owner, value);

    private static object? Private(object owner, string method, params object[] arguments)
        => (owner.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new MissingMethodException(owner.GetType().FullName, method)).Invoke(owner, arguments);
}
