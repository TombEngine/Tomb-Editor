#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TombLib.LevelData.VisualScripting;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>
/// Finds the Lua names that the script of a level or one of its event sets names, so something other than a trigger may act on the object. The script is not run: a name counts when it stands
/// in quotes in the file, outside a comment. A name that the script puts together from parts, or that only a module of it holds, is not found.
/// </summary>
public sealed partial class ScriptedNames
{
    private readonly Dictionary<string, string> _places = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of the <see cref="ScriptedNames"/> class, which reads the script file of the level.</summary>
    /// <param name="settings">The settings of the level. Nothing is found for an engine without level scripts.</param>
    public ScriptedNames(LevelSettings settings)
    {
        if (!settings.Engine.Files.HasLuaScript)
            return;

        string? path = settings.MakeAbsolute(settings.TenLuaScriptFile);

        Add(ReadScript(path), "the level script " + Path.GetFileName(path));

        foreach (EventSet set in settings.AllEventSets)
            Add(TextOf(set), "the event set " + set.Name);
    }

    /// <summary>Finds what names an object.</summary>
    /// <param name="luaName">The Lua name of the object.</param>
    /// <returns>The script or the event set in words, or <see langword="null"/> when nothing names the object.</returns>
    public string? PlaceOf(string? luaName)
        => string.IsNullOrEmpty(luaName) ? null : _places.GetValueOrDefault(luaName);

    private void Add(string text, string place)
    {
        foreach (Match match in QuotedText().Matches(text))
            _places.TryAdd(match.Groups["name"].Value, place);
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

    [GeneratedRegex("""(?<quote>["'])(?<name>.*?)\k<quote>""")]
    private static partial Regex QuotedText();

    // A block over several lines, or the rest of a line.
    [GeneratedRegex(@"--\[(?<level>=*)\[.*?\]\k<level>\]|--[^\n]*", RegexOptions.Singleline)]
    private static partial Regex Comment();
}
