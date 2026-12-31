using System.Globalization;
using System.IO;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Checks;
using TombLib.LevelData.Compilers;
using TombLib.NG;

namespace TombLib.Tests.LevelData.Triggers;

/// <summary>
/// What the triggers of each engine are, as one golden table: which types, targets and values are offered, in which order and under which names, which triggers are valid, what a trigger is in a
/// script, and which words the level compilers write for it. The flip effects, actions and conditions are asked number by number and held in families of ten, so a failure names the engine and the ten.
/// </summary>
/// <remarks>
/// <para>A long list is held by its checksum. The lists come from the catalog of the extended trigger set (<c>NgCatalog.xml</c>), so a change of that catalog changes the lines of its families.</para>
/// <para>It is not run in parallel: a compile changes the working folder of the process.</para>
/// </remarks>
[TestClass]
[DoNotParallelize]
public partial class EngineTriggerGoldenTests
{
    private static readonly string s_goldens = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Tests", "LevelData", "Triggers", "Goldens");
    private static readonly TriggerType[] s_types = Enum.GetValues<TriggerType>();
    private static readonly TriggerTargetType[] s_targetTypes = Enum.GetValues<TriggerTargetType>();

    // The two that differ in their target types; one checksum holds the others.
    private static readonly TriggerType[] s_typesWithTargets = [TriggerType.Trigger, TriggerType.ConditionNg];

    // Only a damaged level holds one of these, and it opens.
    private static readonly int[] s_numbersOfNoEngine = [0, -1];

    // What the target and the timer are while the fields that depend on them are asked for: nothing yet, and numbers that some lists have and others do not.
    private static readonly TriggerParameterUshort?[] s_numbers = [null, new(0), new(1), new(300)];

    private static readonly TriggerParameterUshort s_plugin = new(TriggerLevel.PluginNumber);
    private static readonly TriggerParameterUshort s_unknownPlugin = new(9);

    [TestMethod]
    public void TheTriggersOfTheEngines_StayAsTheyAre()
    {
        using var levels = new Levels();
        var table = new EngineTable();

        AskWhatIsOffered(table, levels);
        AskAboutFields(table, levels);
        AskAboutValidity(table, levels);
        AskAboutScripts(table, levels);
        AskAboutSectorsWithTwo(table, levels);
        AskWhatIsCompiled(table);

        table.Verify(s_goldens, "EngineTriggers");
    }

    [TestMethod]
    public void OnlyAScriptTrigger_HasALineForTheScript()
    {
        using var levels = new Levels();
        TriggerLevel level = levels[TRVersion.Game.TRNG];

        foreach (TriggerType type in s_types)
        {
            foreach (TriggerTargetType targetType in s_targetTypes)
            {
                TriggerInstance trigger = Trigger(type, targetType, null, null, null, null);
                bool isRefused = Answer(() => NgParameterInfo.ExportToScriptTrigger(level.Level, trigger, null)) == nameof(NgParameterInfo.ExceptionScriptNotSupported);

                Assert.AreEqual(!isRefused, NgParameterInfo.IsScriptTrigger(trigger), $"{type} {targetType}");
            }
        }
    }

    private static void AskWhatIsOffered(EngineTable table, Levels levels)
    {
        table.Section("What is offered, in its order");
        table.Ask("the types", game => string.Join(" ", NgParameterInfo.GetTriggerTypeRange(levels[game].Level.Settings)));
        table.AskEach("the types, for the number {0} that names no engine", s_numbersOfNoEngine, (_, number) => string.Join(" ", NgParameterInfo.GetTriggerTypeRange(levels[(TRVersion.Game)number].Level.Settings)));
        table.AskEach("the target types of a trigger of the type {0}", s_typesWithTargets, (game, type) => string.Join(" ", NgParameterInfo.GetTargetTypeRange(levels[game].Level.Settings, type)));
        table.Ask("the target types of every type",
            game => TextChecksumOf(s_types.Select(type => $"{type}: {string.Join(" ", NgParameterInfo.GetTargetTypeRange(levels[game].Level.Settings, type))}")));
        table.AskEach("the target types, for the number {0} that names no engine", s_numbersOfNoEngine,
            (_, number) => string.Join(" ", NgParameterInfo.GetTargetTypeRange(levels[(TRVersion.Game)number].Level.Settings, TriggerType.Trigger)));
        table.Ask("the plugins", game => Entries(NgParameterInfo.GetPluginRange(levels[game].Level.Settings), levels[game].Level));
    }

    private static void AskAboutFields(EngineTable table, Levels levels)
    {
        table.Section("The fields of a trigger: what target, timer and extra take, under which names and in which order");

        foreach (TriggerTargetType targetType in s_targetTypes)
        {
            table.Ask($"every type, with the target type {targetType}",
                game => TextChecksumOf(s_types.SelectMany(type => s_numbers.SelectMany(number => Fields(levels[game].Level, type, targetType, number, number, null)))));
        }

        table.AskEach("every type and target type, for the number {0} that names no engine", s_numbersOfNoEngine, (_, number) => TextChecksumOf(s_types.SelectMany(type => s_targetTypes
            .SelectMany(targetType => s_numbers.SelectMany(value => Fields(levels[(TRVersion.Game)number].Level, type, targetType, value, value, null))))));

        table.AskEach("{0}", TriggerLevel.Families, (game, family) => FieldsOf(levels[game], family, null));
        table.AskEach("a plugin: {0}", TriggerLevel.Families.Where(IsAskedOfPlugins), (game, family) => FieldsOf(levels[game], family, s_plugin));
        table.AskEach("a plugin that the script does not name: {0}", TriggerLevel.Families.Where(IsAskedOfPlugins), (game, family) => FieldsOf(levels[game], family, s_unknownPlugin));
    }

    private static void AskAboutValidity(EngineTable table, Levels levels)
    {
        table.Section("Which triggers are valid");

        foreach (TriggerTargetType targetType in s_targetTypes)
        {
            table.Ask($"every type and every kind of target and timer, with the target type {targetType}", game => TextChecksumOf(s_types.SelectMany(type => levels[game].Things.SelectMany(target => levels[game].Things
                .Select(timer => $"{type} {target.Name} {timer.Name}: {IsValid(levels[game], Trigger(type, targetType, null, target.Parameter, timer.Parameter, null))}")))));
        }

        foreach (TriggerFamily family in TriggerLevel.Families)
        {
            table.Ask($"every kind of parameter and extra: {family.Name}", game => TextChecksumOf(family.Numbers.SelectMany(number => levels[game].Things.SelectMany(parameter => levels[game].Things
                .Select(extra => $"{number} {parameter.Name} {extra.Name}: {IsValid(levels[game], Numbered(family, number, null, parameter.Parameter, extra.Parameter))}")))));
        }
    }

    private static void AskAboutScripts(EngineTable table, Levels levels)
    {
        table.Section("What a trigger is in a script, and what a line of a script is as a trigger");

        foreach (TriggerTargetType targetType in s_targetTypes)
        {
            table.Ask($"exported, every type with the target type {targetType}", game => TextChecksumOf(s_types.SelectMany(type => s_numbers
                .SelectMany(number => Scripts(levels[game], Trigger(type, targetType, null, number, number, null))))));
        }

        table.AskEach("exported: {0}", TriggerLevel.Families, (game, family) => TextChecksumOf(TriggersOf(levels[game].Level, family, null).SelectMany(trigger => Scripts(levels[game], trigger))));
        table.AskEach("exported, of a plugin: {0}", TriggerLevel.Families.Where(IsAskedOfPlugins),
            (game, family) => TextChecksumOf(TriggersOf(levels[game].Level, family, s_plugin).SelectMany(trigger => Scripts(levels[game], trigger))));
        table.AskEach("imported: {0}", TriggerLevel.Families, (game, family) => TextChecksumOf(family.Numbers.SelectMany(number => Lines(family, number, string.Empty)
            .Select(line => line + " = " + Imported(levels[game].Level, line)))));
        table.AskEach("imported, of a plugin: {0}", TriggerLevel.Families.Where(IsAskedOfPlugins), (game, family) => TextChecksumOf(family.Numbers.SelectMany(number => Lines(family, number, "03")
            .Select(line => line + " = " + Imported(levels[game].Level, line)))));
        table.AskEach("the timer word: {0}", TriggerLevel.Families, (game, family) => TextChecksumOf(family.Numbers.Select(number => TimerWord(levels[game].Level.Settings, family, number, null))));
        table.AskEach("the timer word, of a plugin: {0}", TriggerLevel.Families.Where(IsAskedOfPlugins),
            (game, family) => TextChecksumOf(family.Numbers.Select(number => TimerWord(levels[game].Level.Settings, family, number, s_plugin))));
    }

    // Two triggers on one sector, the second with a type, a timer, a one-shot flag and code bits of its own.
    private static void AskAboutSectorsWithTwo(EngineTable table, Levels levels)
    {
        table.Section("Which values of a second trigger the game ignores");

        foreach (TriggerTargetType first in s_targetTypes)
        {
            table.Ask($"every type and second target after a first trigger with the target type {first}", game =>
            {
                var lines = new List<string>();

                foreach (TriggerType type in s_types)
                {
                    foreach (TriggerTargetType second in s_targetTypes)
                        lines.AddRange(FindingsOf(levels[game], FirstValid(levels[game], type, first), FirstValid(levels[game], TriggerType.Trigger, second)).Select(finding => $"{type} {second}: {finding}"));
                }

                return TextChecksumOf(lines);
            });
        }
    }

    // The families that the numbers of the plugin of the level are in, and one that they are not in.
    private static bool IsAskedOfPlugins(TriggerFamily family)
        => family.Numbers[0] is 0 or 10;

    private static string FieldsOf(TriggerLevel level, TriggerFamily family, ITriggerParameter? plugin)
        => TextChecksumOf(family.Numbers.SelectMany(number => family.IsNumberInTarget
            ? Fields(level.Level, family.Type, family.TargetType, new TriggerParameterUshort(number), new TriggerParameterUshort(0), plugin)
            : Fields(level.Level, family.Type, family.TargetType, new TriggerParameterUshort(0), new TriggerParameterUshort(number), plugin)));

    private static IEnumerable<string> Fields(Level level, TriggerType type, TriggerTargetType targetType, ITriggerParameter? target, ITriggerParameter? timer, ITriggerParameter? plugin)
    {
        LevelSettings settings = level.Settings;

        yield return $"{type} {targetType} {target} {timer}";
        yield return "target " + Entries(NgParameterInfo.GetTargetRange(settings, type, targetType, timer, plugin), level);
        yield return "timer " + Entries(NgParameterInfo.GetTimerRange(settings, type, targetType, target, plugin), level);
        yield return "extra " + Entries(NgParameterInfo.GetExtraRange(settings, type, targetType, target, timer, plugin, out bool isButtons), level) + (isButtons ? " as buttons" : string.Empty);
    }

    // The kind of a range and what the field shows for it: the entries with their numbers, or that any number goes.
    private static string Entries(NgParameterRange range, Level level)
        => range.Kind + ": " + Answer(() => range.BuildList(level) is { } entries ? string.Join("; ", entries.Select(EntryText)) : "any number");

    private static string EntryText(ITriggerParameter entry)
        => entry is TriggerParameterUshort number ? number.Key.ToString(CultureInfo.InvariantCulture) + "=" + number : entry.GetType().Name + " " + entry;

    // The triggers of a family that the window can make: each number with the first and with the last entry of its other fields.
    private static IEnumerable<TriggerInstance> TriggersOf(Level level, TriggerFamily family, ITriggerParameter? plugin)
    {
        foreach (ushort number in family.Numbers)
        {
            var key = new TriggerParameterUshort(number);
            NgParameterRange parameter = family.IsNumberInTarget
                ? NgParameterInfo.GetTimerRange(level.Settings, family.Type, family.TargetType, key, plugin)
                : NgParameterInfo.GetTargetRange(level.Settings, family.Type, family.TargetType, key, plugin);
            NgParameterRange extra = NgParameterInfo.GetExtraRange(level.Settings, family.Type, family.TargetType, key, key, plugin, out _);

            yield return Numbered(family, number, plugin, EntryOf(parameter, level, last: false), EntryOf(extra, level, last: false));
            yield return Numbered(family, number, plugin, EntryOf(parameter, level, last: true), EntryOf(extra, level, last: true));
        }
    }

    // An entry of a list as the window takes it; a list that cannot be made and a field of any number take a number.
    private static ITriggerParameter? EntryOf(NgParameterRange range, Level level, bool last)
    {
        if (range.IsEmpty)
            return null;

        try
        {
            if (range.BuildList(level)?.ToList() is { Count: > 0 } entries)
                return last ? entries[^1] : entries[0];
        }
        catch (Exception exception) when (exception is not UnitTestAssertException)
        {
            // The field shows a number box then.
        }

        return new TriggerParameterUshort(last ? (ushort)200 : (ushort)2);
    }

    private static TriggerInstance Numbered(TriggerFamily family, ushort number, ITriggerParameter? plugin, ITriggerParameter? parameter, ITriggerParameter? extra)
    {
        var key = new TriggerParameterUshort(number);

        return family.IsNumberInTarget
            ? Trigger(family.Type, family.TargetType, plugin, key, parameter, extra)
            : Trigger(family.Type, family.TargetType, plugin, parameter, key, extra);
    }

    private static TriggerInstance Trigger(TriggerType type, TriggerTargetType targetType, ITriggerParameter? plugin, ITriggerParameter? target, ITriggerParameter? timer, ITriggerParameter? extra)
        => new(new RectangleInt2(1, 1, 1, 1)) { TriggerType = type, TargetType = targetType, Plugin = plugin, Target = target, Timer = timer, Extra = extra };

    private static string IsValid(TriggerLevel level, TriggerInstance trigger)
        => Answer(() => NgParameterInfo.TriggerIsValid(level.Level.Settings, trigger) ? "yes" : "no");

    // The line of a trigger for a script, with its comments, and as the command of an animation at a frame and at every frame.
    private static IEnumerable<string> Scripts(TriggerLevel level, TriggerInstance trigger)
    {
        yield return trigger.ToString();
        yield return Answer(() => NgParameterInfo.ExportToScriptTrigger(level.Level, trigger, null));
        yield return Answer(() => NgParameterInfo.ExportToScriptTrigger(level.Level, trigger, null, true));
        yield return Answer(() => NgParameterInfo.ExportToScriptTrigger(level.Level, trigger, 5));
        yield return Answer(() => NgParameterInfo.ExportToScriptTrigger(level.Level, trigger, -1));
    }

    private static IEnumerable<string> Lines(TriggerFamily family, ushort number, string plugin)
    {
        string[] masks = family.TargetType switch
        {
            TriggerTargetType.FlipEffect => ["2000"],
            TriggerTargetType.ActionNg => ["4000", "5000"],
            _ => ["8000", "9000"]
        };

        return masks.Select(mask => family.IsNumberInTarget
            ? $"${plugin}{mask},{number},$0102"
            : $"${plugin}{mask},2,${(ushort)(0x0100 | number):X4}");
    }

    private static string Imported(Level level, string line)
    {
        return Answer(() => NgParameterInfo.ImportFromScriptTrigger(level, line) is { } trigger
            ? $"{trigger.TriggerType} {trigger.TargetType} {trigger.Plugin} | {trigger.Target} | {trigger.Timer} | {trigger.Extra}"
            : "no trigger");
    }

    private static string TimerWord(LevelSettings settings, TriggerFamily family, ushort number, ITriggerParameter? plugin)
        => Answer(() => $"{number}: {NgParameterInfo.EncodeNGRealTimer(settings, family.TargetType, family.Type, plugin, number, ushort.MaxValue, static bound => (ushort)(0x1234 & bound), static bound => (ushort)(0x0056 & bound)):X4}");

    // The first trigger of a type and a target type that the engine takes; null when it takes none.
    private static TriggerInstance? FirstValid(TriggerLevel level, TriggerType type, TriggerTargetType targetType)
    {
        TriggerInstance[] candidates = [.. from target in level.Things from timer in level.Things from extra in level.Things.Take(2) select Trigger(type, targetType, null, target.Parameter, timer.Parameter, extra.Parameter)];

        if (targetType is TriggerTargetType.FlipEffect or TriggerTargetType.ActionNg || type == TriggerType.ConditionNg)
            candidates = [.. TriggerLevel.Families.Where(family => family.Numbers[0] is 0 or 50 && family.Type == type && family.TargetType == targetType).SelectMany(family => TriggersOf(level.Level, family, null)), .. candidates];

        return candidates.FirstOrDefault(trigger => NgParameterInfo.TriggerIsValid(level.Level.Settings, trigger));
    }

    private static IEnumerable<string> FindingsOf(TriggerLevel level, TriggerInstance? first, TriggerInstance? second)
    {
        if (first is null || second is null)
            return ["not in this engine"];

        // A change per value, so that each of them is asked on its own.
        (Action<TriggerInstance> Change, Action<TriggerInstance> Restore)[] changes =
        [
            (static trigger => trigger.OneShot = true, static trigger => trigger.OneShot = false),
            (static trigger => trigger.CodeBits = 1, static trigger => trigger.CodeBits = 0x1F)
        ];

        var findings = new List<string>();

        level.Hall.AddObject(level.Level, first);
        level.Hall.AddObject(level.Level, second);

        try
        {
            foreach ((Action<TriggerInstance> change, Action<TriggerInstance> restore) in changes)
            {
                change(second);
                findings.AddRange(new TriggerCheck().Run(level.Level).Select(static finding => finding.Message.ToString()));
                restore(second);
            }

            // The timer that a number box or a list has beside the one of the first trigger.
            if (second.Timer is TriggerParameterUshort timer)
            {
                second.Timer = new TriggerParameterUshort((ushort)(timer.Key + 1));
                findings.AddRange(new TriggerCheck().Run(level.Level).Select(static finding => finding.Message.ToString()));
                second.Timer = timer;
            }
        }
        finally
        {
            level.Hall.RemoveObject(level.Level, second);
            level.Hall.RemoveObject(level.Level, first);
        }

        return findings;
    }

    private static string Answer(Func<string> ask)
    {
        try
        {
            return ask();
        }
        catch (Exception exception) when (exception is not UnitTestAssertException)
        {
            return exception.GetType().Name;
        }
    }

    // Short enough for a column of the table.
    private static string TextChecksumOf(IEnumerable<string> lines)
        => TextChecksum.OfLines(lines)[^8..];

    /// <summary>One level for each engine, made on the first question about it.</summary>
    private sealed class Levels : IDisposable
    {
        private readonly Dictionary<TRVersion.Game, TriggerLevel> _levels = [];

        public TriggerLevel this[TRVersion.Game engine]
        {
            get
            {
                if (!_levels.TryGetValue(engine, out TriggerLevel? level))
                    _levels.Add(engine, level = new TriggerLevel(engine));

                return level;
            }
        }

        public void Dispose()
        {
            foreach (TriggerLevel level in _levels.Values)
                level.Dispose();
        }
    }
}
