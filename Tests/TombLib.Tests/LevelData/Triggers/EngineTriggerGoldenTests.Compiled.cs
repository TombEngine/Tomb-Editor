using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Compilers;
using TombLib.NG;

namespace TombLib.Tests.LevelData.Triggers;

// What the level compilers write for the triggers: a level with one trigger on each sector, compiled once for each engine.
public partial class EngineTriggerGoldenTests
{
    private const int RoomSize = 18;
    private const int SectorsOfARow = RoomSize - 2;

    private const string TypesName = "every type and target type";
    private const string PluginPrefix = "a plugin: ";

    private static void AskWhatIsCompiled(EngineTable table)
    {
        var compiled = new Dictionary<TRVersion.Game, CompiledTriggers>();

        CompiledTriggers Of(TRVersion.Game game)
        {
            if (!compiled.TryGetValue(game, out CompiledTriggers? triggers))
                compiled.Add(game, triggers = Compile(game));

            return triggers;
        }

        table.Section("The words of the level file, for a sector with one trigger");
        table.Ask("the triggers of all families, and how many words they are", game => Of(game).Whole);
        table.Ask("the warnings about them", game => Of(game).Warnings);

        // Tomb Engine keeps the triggers of all sectors in one list, which the first question holds.
        foreach (string name in new[] { TypesName }.Concat(TriggerLevel.Families.Select(static family => family.Name)).Concat(TriggerLevel.Families.Where(IsAskedOfPlugins).Select(static family => PluginPrefix + family.Name)))
            table.Ask(name, game => game == TRVersion.Game.TombEngine ? null : Of(game).Words[name]);
    }

    private static CompiledTriggers Compile(TRVersion.Game game)
    {
        var sectors = new List<(string Name, Room Room, VectorInt2 Position)>();
        TriggerLevel? things = null;

        Level level = CompileLevels.Build(builder =>
        {
            things = new TriggerLevel(builder);

            foreach ((string name, TriggerInstance trigger) in EveryTrigger(things))
            {
                (int index, int rest) = Math.DivRem(sectors.Count, SectorsOfARow * SectorsOfARow);
                Room room = rest == 0 ? builder.AddRoom("Triggers " + index, RoomSize, RoomSize, new VectorInt3(index * RoomSize, 0, 40)).Room : sectors[^1].Room;
                var position = new VectorInt2(1 + (rest % SectorsOfARow), 1 + (rest / SectorsOfARow));

                trigger.Area = new RectangleInt2(position, position);
                room.AddObject(builder.Level, trigger);
                sectors.Add((name, room, position));
            }
        }, game);

        using (things)
        {
            var words = new Dictionary<string, string>(StringComparer.Ordinal);
            string whole = string.Empty;

            level.Settings.FastMode = true;

            CompiledLevel result = CompiledLevel.Compile(level, compiler =>
            {
                var floorData = (IReadOnlyCollection<ushort>)CompilerStateText.RequiredField(compiler, "_floorData");

                whole = $"{TextChecksumOf(floorData.Select(static word => word.ToString("X4")))} {floorData.Count}";

                if (compiler is LevelCompilerClassicTR classic)
                {
                    foreach (IGrouping<string, (string Name, Room Room, VectorInt2 Position)> family in sectors.GroupBy(static sector => sector.Name))
                        words.Add(family.Key, TextChecksumOf(family.Select(sector => WordsOf(classic, sector.Room, sector.Position))));
                }

                return string.Empty;
            }, TriggerLevel.WritePlugin);

            return new CompiledTriggers(whole, words, $"{TextChecksumOf(result.Warnings)} {result.Warnings.Count}");
        }
    }

    private static string WordsOf(LevelCompilerClassicTR compiler, Room room, VectorInt2 position)
    {
        (List<ushort> words, List<byte> pluginBytes) = ClassicFloorData.Build(compiler, room, position);

        return $"{Convert.ToHexString(pluginBytes.ToArray())} {string.Join(" ", words.Select(static word => word.ToString("X4")))}";
    }

    // The triggers that the window can make: each type with each target type, and each number of a family with the first and with the last entry of its other fields.
    private static IEnumerable<(string Name, TriggerInstance Trigger)> EveryTrigger(TriggerLevel level)
    {
        foreach (TriggerType type in s_types)
        {
            foreach (TriggerTargetType targetType in s_targetTypes)
            {
                NgParameterRange target = NgParameterInfo.GetTargetRange(level.Level.Settings, type, targetType, new TriggerParameterUshort(1), null);
                NgParameterRange timer = NgParameterInfo.GetTimerRange(level.Level.Settings, type, targetType, new TriggerParameterUshort(1), null);
                ITriggerParameter? firstTarget = type == TriggerType.ConditionNg || targetType is TriggerTargetType.ActionNg ? EntryOf(target, level.Level, last: false) : EntryOf(target, level.Level, last: true);

                yield return (TypesName, Trigger(type, targetType, null, firstTarget, EntryOf(timer, level.Level, last: false), null));
            }
        }

        foreach (TriggerFamily family in TriggerLevel.Families)
        {
            foreach (TriggerInstance trigger in TriggersOf(level.Level, family, null))
                yield return (family.Name, trigger);
        }

        foreach (TriggerFamily family in TriggerLevel.Families.Where(IsAskedOfPlugins))
        {
            foreach (TriggerInstance trigger in TriggersOf(level.Level, family, s_plugin))
                yield return (PluginPrefix + family.Name, trigger);
        }
    }

    private sealed record CompiledTriggers(string Whole, IReadOnlyDictionary<string, string> Words, string Warnings);
}
