#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using TombLib.AgentGuides;
using TombLib.LevelData;
using TombLib.Wad.Catalog;

namespace TombEditor.Commands.Placeables;

/// <summary>What is written about one object, or about a row of objects that work alike.</summary>
/// <param name="Names">The names of the slots, as the heading of the entry gives them.</param>
/// <param name="Group">The title of the group that the entry stands in.</param>
/// <param name="Slots">The ids of the slots in the engine, in their order.</param>
/// <param name="Wishes">The words that a builder may use for the object.</param>
/// <param name="Purpose">What the object is for, in a few words.</param>
/// <param name="Brings">What the object brings along.</param>
/// <param name="Needs">What the object still needs.</param>
/// <param name="Ocb">What the OCB does, or <see langword="null"/>.</param>
/// <param name="Place">How to place the object, or <see langword="null"/>.</param>
/// <param name="Stand">Whether Lara can stand on it; it begins with yes or no.</param>
public sealed record ObjectHandbookEntry(
    string Names,
    string Group,
    IReadOnlyList<uint> Slots,
    string Wishes,
    string Purpose,
    string Brings,
    string Needs,
    string? Ocb,
    string? Place,
    string Stand)
{
    /// <summary>Gets a value indicating whether Lara can stand on the object.</summary>
    public bool CarriesLara
        => Stand.StartsWith("yes", StringComparison.Ordinal);
}

/// <summary>
/// The object handbook: what the objects of an engine are for, what they bring along and what they need. It is written in <c>docs/level-objects.md</c> and built into the program.
/// </summary>
/// <remarks>
/// <para>
/// The text has a chapter (<c># </c>) for each engine, groups (<c>## </c>) and entries (<c>### </c>) with one line for each field; the head of the text explains the form. A chapter counts for
/// the engine alone: a slot without an entry is not described, and nothing is taken over from another engine. The one exception is TRNG, which runs on the engine of TR4 and so takes the entries of TR4
/// for the slots that its own chapter does not describe.
/// </para>
/// <para>
/// A heading names slots of the engine catalog (TR4, TRNG, Tomb Engine). Where the names of the catalog are not unique, the field <c>slots</c> gives the ids, for TRX by game.
/// </para>
/// </remarks>
public sealed class ObjectHandbook
{
    /// <summary>The name of the handbook in the resources of the program.</summary>
    public const string ResourceName = "TombEditor.Commands.Placeables.level-objects.md";

    private static readonly Regex s_field = new("^- (?<name>slots|wish|for|brings|needs|ocb|place|stand): (?<text>.*)$", RegexOptions.CultureInvariant);
    private static readonly Regex s_row = new(@"^(?<stem>.*?)(?<first>\d+) to (?<last>\d+)$", RegexOptions.CultureInvariant);

    private static readonly Lazy<ObjectHandbook> s_embedded = new(static () => new ObjectHandbook(GuideText.OfResource(typeof(ObjectHandbook).Assembly, ResourceName).Whole));

    private readonly IReadOnlyDictionary<string, IReadOnlyList<RawGroup>> _chapters;
    private readonly ConcurrentDictionary<TRVersion.Game, Chapter> _byEngine = new();

    /// <summary>Makes a handbook of a text.</summary>
    /// <param name="text">The text, in Markdown.</param>
    public ObjectHandbook(string text)
        => _chapters = Parse(text.ReplaceLineEndings("\n"));

    /// <summary>Gets the handbook that the program carries.</summary>
    public static ObjectHandbook Embedded
        => s_embedded.Value;

    /// <summary>Gets what is written for an engine.</summary>
    /// <param name="game">The game version.</param>
    /// <returns>The entries; none for an engine without a chapter.</returns>
    /// <exception cref="FormatException">An entry names a slot that the engine does not have, or lacks a field.</exception>
    public Chapter Of(TRVersion.Game game)
        => _byEngine.GetOrAdd(game, Read);

    private Chapter Read(TRVersion.Game game)
    {
        var entries = new List<ObjectHandbookEntry>();
        var remarks = new Dictionary<uint, string>();
        var taken = new HashSet<uint>();
        Dictionary<string, uint> slotsByName = SlotsByName(game);

        foreach (string name in ChaptersOf(game))
        {
            if (!_chapters.TryGetValue(name, out IReadOnlyList<RawGroup>? groups))
                continue;

            // A slot belongs to the first chapter that describes it, so the slots of this chapter count only for the next one.
            var described = new HashSet<uint>();

            foreach (RawGroup group in groups)
            {
                foreach (RawEntry entry in group.Entries)
                {
                    uint[] slots = [.. SlotsOf(game, entry, slotsByName).Where(slot => !taken.Contains(slot))];

                    if (slots.Length == 0)
                        continue;

                    described.UnionWith(slots);
                    entries.Add(Describe(group, entry, slots));
                }

                IEnumerable<uint> listed = group.Defaults.TryGetValue("slots", out string? numbers)
                    ? Numbered(game, numbers)
                    : group.Listed.SelectMany(names => Named(names, slotsByName));

                foreach (uint slot in listed)
                {
                    if (!taken.Contains(slot) && described.Add(slot))
                        remarks[slot] = group.Text;
                }
            }

            taken.UnionWith(described);
        }

        return new Chapter(entries, remarks);
    }

    private static ObjectHandbookEntry Describe(RawGroup group, RawEntry entry, IReadOnlyList<uint> slots)
    {
        return new ObjectHandbookEntry(
            entry.Names,
            group.Title,
            slots,
            Field("wish"),
            Field("for"),
            Field("brings"),
            Field("needs"),
            entry.Fields.GetValueOrDefault("ocb"),
            entry.Fields.GetValueOrDefault("place"),
            entry.Fields.GetValueOrDefault("stand") ?? group.Defaults.GetValueOrDefault("stand") ?? throw Missing("stand"));

        string Field(string name)
            => entry.Fields.GetValueOrDefault(name) ?? throw Missing(name);

        FormatException Missing(string name)
            => new($"The entry {entry.Names} of the object handbook has no field {name}.");
    }

    private static string[] ChaptersOf(TRVersion.Game game)
        => game switch
        {
            TRVersion.Game.TRNG or TRVersion.Game.TRNGCE => ["TRNG", "TR4"],
            TRVersion.Game.TR1X or TRVersion.Game.TR2X or TRVersion.Game.TR3X => ["TRX"],
            _ => [game.ToString()]
        };

    private static Dictionary<string, uint> SlotsByName(TRVersion.Game game)
    {
        var slots = new Dictionary<string, uint>(StringComparer.Ordinal);

        foreach ((uint id, string name) in TrCatalog.GetAllMoveables(game))
            slots.TryAdd(name, id);

        return slots;
    }

    private static IEnumerable<uint> SlotsOf(TRVersion.Game game, RawEntry entry, Dictionary<string, uint> slotsByName)
    {
        return entry.Fields.TryGetValue("slots", out string? slots)
            ? Numbered(game, slots)
            : Named(entry.Names, slotsByName).Distinct().Order();
    }

    private static IEnumerable<uint> Numbered(TRVersion.Game game, string slots)
    {
        if (!game.IsTRX())
            return Numbered(slots);

        // The numbers of a TRX entry come by game, such as "TR1 179; TR2 253". An entry without a number for the game does not count for it.
        string prefix = game.Native() + " ";

        return slots.Split("; ").Where(part => part.StartsWith(prefix, StringComparison.Ordinal)).SelectMany(part => Numbered(part[prefix.Length..]));
    }

    private static IEnumerable<uint> Numbered(string numbers)
    {
        foreach (string part in numbers.Split(", "))
        {
            string[] ends = part.Split('-');
            uint first = uint.Parse(ends[0], CultureInfo.InvariantCulture);
            uint last = uint.Parse(ends[^1], CultureInfo.InvariantCulture);

            for (uint slot = first; slot <= last; slot++)
                yield return slot;
        }
    }

    private static IEnumerable<uint> Named(string names, Dictionary<string, uint> slotsByName)
    {
        foreach (string name in names.Split(", ").SelectMany(NamesOfRow))
        {
            if (!name.Contains('*'))
            {
                yield return slotsByName.TryGetValue(name, out uint slot) ? slot : throw Unknown(name);

                continue;
            }

            var pattern = new Regex("^" + Regex.Escape(name).Replace(@"\*", "[0-9]+", StringComparison.Ordinal) + "$", RegexOptions.CultureInvariant);
            uint[] matches = [.. slotsByName.Where(pair => pattern.IsMatch(pair.Key)).Select(static pair => pair.Value)];

            foreach (uint match in matches.Length > 0 ? matches : throw Unknown(name))
                yield return match;
        }

        static FormatException Unknown(string name)
            => new($"The object handbook names a slot that the engine does not have: {name}.");
    }

    // "DOOR_TYPE1 to 3" stands for DOOR_TYPE1, DOOR_TYPE2 and DOOR_TYPE3.
    private static IEnumerable<string> NamesOfRow(string name)
    {
        if (s_row.Match(name) is not { Success: true } row)
            return [name];

        int first = int.Parse(row.Groups["first"].Value, CultureInfo.InvariantCulture);
        int last = int.Parse(row.Groups["last"].Value, CultureInfo.InvariantCulture);

        return Enumerable.Range(first, last - first + 1).Select(number => row.Groups["stem"].Value + number.ToString(CultureInfo.InvariantCulture));
    }

    private static Dictionary<string, IReadOnlyList<RawGroup>> Parse(string text)
    {
        var chapters = new Dictionary<string, IReadOnlyList<RawGroup>>(StringComparer.Ordinal);
        List<RawGroup>? chapter = null;
        RawGroup? group = null;
        RawEntry? entry = null;

        foreach (string line in LogicalLines(text))
        {
            if (line.StartsWith("# ", StringComparison.Ordinal))
            {
                chapters.Add(line[2..], chapter = []);
                (group, entry) = (null, null);
            }
            else if (chapter is not null && line.StartsWith("## ", StringComparison.Ordinal))
            {
                chapter.Add(group = new RawGroup(line[3..]));
                entry = null;
            }
            else if (group is not null && line.StartsWith("### ", StringComparison.Ordinal))
            {
                group.Entries.Add(entry = new RawEntry(line[4..]));
            }
            else if (group is not null && s_field.Match(line) is { Success: true } field)
            {
                (entry?.Fields ?? group.Defaults).Add(field.Groups["name"].Value, field.Groups["text"].Value);
            }
            else if (group is not null && entry is null && line.StartsWith("- ", StringComparison.Ordinal))
            {
                group.Listed.Add(line[2..]);
            }
            else if (group is not null && entry is null && line.Length > 0)
            {
                group.Text = group.Text.Length == 0 ? line : group.Text + " " + line;
            }
        }

        return chapters;
    }

    // An indented line goes on with the line above it.
    private static List<string> LogicalLines(string text)
    {
        var lines = new List<string>();

        foreach (string line in text.Split('\n'))
        {
            if (lines.Count > 0 && line.StartsWith("  ", StringComparison.Ordinal))
                lines[^1] += " " + line.Trim();
            else
                lines.Add(line);
        }

        return lines;
    }

    /// <summary>What the handbook holds for one engine.</summary>
    public sealed class Chapter
    {
        private readonly IReadOnlyDictionary<uint, ObjectHandbookEntry> _bySlot;
        private readonly IReadOnlyDictionary<uint, string> _remarks;

        internal Chapter(IReadOnlyList<ObjectHandbookEntry> entries, IReadOnlyDictionary<uint, string> remarks)
        {
            Entries = entries;
            _remarks = remarks;

            var bySlot = new Dictionary<uint, ObjectHandbookEntry>();

            foreach (ObjectHandbookEntry entry in entries)
            {
                foreach (uint slot in entry.Slots)
                {
                    if (!bySlot.TryAdd(slot, entry))
                        throw new FormatException($"The object handbook describes the slot {slot} twice: in {bySlot[slot].Names} and in {entry.Names}.");
                }
            }

            _bySlot = bySlot;
        }

        /// <summary>Gets the entries, in the order of the text.</summary>
        public IReadOnlyList<ObjectHandbookEntry> Entries { get; }

        /// <summary>Gets the entry of a slot.</summary>
        /// <param name="slot">The id of the slot.</param>
        /// <returns>The entry, or <see langword="null"/> when nothing is written about the slot.</returns>
        public ObjectHandbookEntry? Find(uint slot)
            => _bySlot.GetValueOrDefault(slot);

        /// <summary>Gets why a slot is not worth placing.</summary>
        /// <param name="slot">The id of the slot.</param>
        /// <returns>The remark, or <see langword="null"/> when the slot is not in a list of such slots.</returns>
        public string? FindRemark(uint slot)
            => _remarks.GetValueOrDefault(slot);
    }

    private sealed class RawGroup(string title)
    {
        public string Title { get; } = title;

        public string Text { get; set; } = string.Empty;

        public Dictionary<string, string> Defaults { get; } = new(StringComparer.Ordinal);

        public List<RawEntry> Entries { get; } = [];

        // Lines of slot names without an entry, for slots that are not worth placing.
        public List<string> Listed { get; } = [];
    }

    private sealed class RawEntry(string names)
    {
        public string Names { get; } = names;

        public Dictionary<string, string> Fields { get; } = new(StringComparer.Ordinal);
    }
}
