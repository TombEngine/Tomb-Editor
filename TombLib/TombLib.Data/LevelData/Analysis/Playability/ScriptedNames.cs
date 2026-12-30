#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TombLib.LevelData.VisualScripting;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>
/// Finds the objects that the script of a level or one of its event sets names, so something other than a trigger may act on them. The script is not run: a name counts when it stands
/// in quotes in the file or in a module that the file requires, outside a comment. A script can also name all objects of a slot (<c>ObjID.BAT</c>), or put numbered names together
/// (<c>"guard_" .. i</c>), which counts for every name that is the quoted part and a number.
/// </summary>
/// <remarks>The modules of the engine itself (<c>Engine.*</c>) are not read: they take the names from the caller.</remarks>
public sealed partial class ScriptedNames
{
    // The game looks for a module from its Scripts folder, and the script of a level is in it or a folder or two below.
    private const int MaxFoldersUp = 3;

    // The numbers of the room flags in the list of the nodes that set one.
    private const string WaterFlag = "0";
    private const string QuicksandFlag = "1";

    private static readonly FindingFormat s_levelScript = new("Playability.LevelScript", "the level script {0}");
    private static readonly FindingFormat s_scriptModule = new("Playability.ScriptModule", "the script module {0}");
    private static readonly FindingFormat s_eventSet = new("Playability.EventSet", "the event set {0}");

    private readonly Dictionary<string, FindingText> _places = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FindingText> _numberedPlaces = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FindingText> _slotPlaces = new(StringComparer.Ordinal);
    private readonly List<(string Text, FindingText Place)> _scripts = [];
    private readonly List<(TriggerNode Node, FindingText Place)> _nodes = [];

    /// <summary>Initializes a new instance of the <see cref="ScriptedNames"/> class, which reads the script file of the level.</summary>
    /// <param name="settings">The settings of the level. Nothing is found for an engine without level scripts.</param>
    public ScriptedNames(LevelSettings settings)
    {
        if (!settings.Engine.Files.HasLuaScript)
            return;

        string? path = settings.MakeAbsolute(settings.TenLuaScriptFile);

        AddScript(path, s_levelScript, new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        foreach (EventSet set in settings.AllEventSets)
        {
            FindingText place = s_eventSet.With(set.Name);
            Add(TextOf(set), place);
            _nodes.AddRange(NodesOf(set).Select(node => (node, place)));
        }
    }

    /// <summary>Gets what turns a flip map without a trigger, in words, or <see langword="null"/> when no script and no event set does.</summary>
    public FindingText? PlaceTurningFlipMaps
        => _scripts.Find(static script => FlipMapCall().IsMatch(script.Text)).Place ?? _nodes.Find(static at => at.Node.Function.EndsWith("ToggleFlipMap", StringComparison.Ordinal)).Place;

    /// <summary>Gets what floods or drains rooms, in words, or <see langword="null"/> when no script and no event set does.</summary>
    public FindingText? PlaceFloodingRooms
        => _scripts.Find(static script => FloodedRoom().IsMatch(script.Text)).Place
            ?? _nodes.Find(static at => at.Node.Function.Contains(".SetRoomFlag", StringComparison.Ordinal) && at.Node.Arguments.ElementAtOrDefault(1).Value is WaterFlag or QuicksandFlag).Place;

    /// <summary>Gets what ends the level without a trigger, in words, or <see langword="null"/> when no script and no event set does.</summary>
    public FindingText? PlaceEndingLevel
        => _scripts.Find(static script => EndLevelCall().IsMatch(script.Text)).Place ?? _nodes.Find(static at => at.Node.Function.EndsWith(".EndLevel", StringComparison.Ordinal)).Place;

    /// <summary>Finds what moves Lara to another place.</summary>
    /// <param name="luaName">The Lua name of Lara, or <see langword="null"/> when she has none.</param>
    /// <returns>The script or the event set in words, or <see langword="null"/> when nothing does.</returns>
    public FindingText? PlaceMovingLara(string? luaName)
    {
        if (_scripts.Find(static script => MovedLara().IsMatch(script.Text)).Place is { } script)
            return script;

        if (string.IsNullOrEmpty(luaName))
            return null;

        // A node that changes a position and names her, or a script that names her and moves something.
        return _nodes.Find(at => MovingNode().IsMatch(at.Node.Function) && at.Node.Arguments.Any(argument => argument.Value.Contains($"\"{luaName}\"", StringComparison.Ordinal))).Place
            ?? _scripts.Find(script => QuotedText().Matches(script.Text).Any(name => name.Groups["name"].Value == luaName) && MovedObject().IsMatch(script.Text)).Place;
    }

    /// <summary>Finds what names an object, or all objects of its slot.</summary>
    /// <param name="moveable">The object.</param>
    /// <param name="game">The game version of the level.</param>
    /// <returns>The script or the event set in words, or <see langword="null"/> when nothing names the object.</returns>
    public FindingText? PlaceOf(MoveableInstance moveable, TRVersion.Game game)
        => PlaceOf(moveable.LuaName) ?? PlaceOfSlot(PlayRoles.SlotName(game, moveable.WadObjectId.TypeId));

    /// <summary>Finds what names an object.</summary>
    /// <param name="luaName">The Lua name of the object.</param>
    /// <returns>The script or the event set in words, or <see langword="null"/> when nothing names the object.</returns>
    public FindingText? PlaceOf(string? luaName)
    {
        if (string.IsNullOrEmpty(luaName))
            return null;

        if (_places.TryGetValue(luaName, out FindingText? place))
            return place;

        string stem = luaName.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
        return stem.Length < luaName.Length ? _numberedPlaces.GetValueOrDefault(stem) : null;
    }

    /// <summary>Finds what names all objects of a slot.</summary>
    /// <param name="slotName">The name of the slot, as the engine and its catalog have it.</param>
    /// <returns>The script or the event set in words, or <see langword="null"/> when nothing names the slot.</returns>
    public FindingText? PlaceOfSlot(string slotName)
        => _slotPlaces.GetValueOrDefault(slotName);

    private void AddScript(string? path, FindingFormat kind, HashSet<string> read)
    {
        if (string.IsNullOrEmpty(path) || !read.Add(path))
            return;

        string text = ReadScript(path);
        FindingText place = kind.With(Path.GetFileName(path));
        Add(text, place);
        _scripts.Add((text, place));

        foreach (Match match in RequiredModule().Matches(text))
            AddScript(ModuleFile(path, match.Groups["module"].Value), s_scriptModule, read);
    }

    private static string? ModuleFile(string scriptPath, string module)
    {
        if (module.StartsWith("Engine.", StringComparison.OrdinalIgnoreCase))
            return null;

        string file = module.Replace('.', '/') + ".lua";
        string? folder = Path.GetDirectoryName(scriptPath);

        for (int up = 0; up < MaxFoldersUp && !string.IsNullOrEmpty(folder); up++)
        {
            string path = Path.Combine(folder, file);

            if (File.Exists(path))
                return path;

            folder = Path.GetDirectoryName(folder);
        }

        return null;
    }

    private void Add(string text, FindingText place)
    {
        foreach (Match match in QuotedText().Matches(text))
            (match.Groups["joined"].Success ? _numberedPlaces : _places).TryAdd(match.Groups["name"].Value, place);

        foreach (Match match in NamedSlot().Matches(text))
            _slotPlaces.TryAdd(match.Groups["slot"].Value, place);
    }

    private static string ReadScript(string? path)
    {
        try
        {
            return File.Exists(path) ? Comment().Replace(File.ReadAllText(path), string.Empty) : string.Empty;
        }
        catch (Exception exc) when (exc is IOException or UnauthorizedAccessException)
        {
            // Without the script nothing is known about it, as for a level that has none.
            return string.Empty;
        }
    }

    private static string TextOf(EventSet set)
        => string.Join('\n', set.Events.Values.SelectMany(static levelEvent => TriggerNode.LinearizeNodes(levelEvent.Nodes)
            .SelectMany(static node => node.Arguments)
            .Select(static argument => argument.Value)
            .Append(levelEvent.Argument)));

    private static IEnumerable<TriggerNode> NodesOf(EventSet set)
        => set.Events.Values.SelectMany(static levelEvent => TriggerNode.LinearizeNodes(levelEvent.Nodes));

    [GeneratedRegex(@"\bFlipMap\s*\(")]
    private static partial Regex FlipMapCall();

    [GeneratedRegex(@"\bLara\s*:\s*Set(Position|Room)")]
    private static partial Regex MovedLara();

    [GeneratedRegex(@":\s*Set(Position|Room)")]
    private static partial Regex MovedObject();

    [GeneratedRegex(@":\s*SetFlag\s*\([^)\n]*\b(WATER|QUICKSAND)\b")]
    private static partial Regex FloodedRoom();

    [GeneratedRegex(@"\bEndLevel\s*\(")]
    private static partial Regex EndLevelCall();

    // The nodes that ask for a position start with Get, Test or Check.
    [GeneratedRegex(@"\.(?!Get|Test|Check|Is)\w*(Position|ShiftMoveable)\w*$")]
    private static partial Regex MovingNode();

    [GeneratedRegex("""(?<quote>["'])(?<name>.*?)\k<quote>(?<joined>\s*\.\.)?""")]
    private static partial Regex QuotedText();

    [GeneratedRegex("""\bObjID\s*\.\s*(?<slot>\w+)""")]
    private static partial Regex NamedSlot();

    [GeneratedRegex("""\brequire\s*\(?\s*["'](?<module>[^"']+)["']""")]
    private static partial Regex RequiredModule();

    // A block over several lines, or the rest of a line.
    [GeneratedRegex(@"--\[(?<level>=*)\[.*?\]\k<level>\]|--[^\n]*", RegexOptions.Singleline)]
    private static partial Regex Comment();
}
