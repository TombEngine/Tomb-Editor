#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.VisualScripting;
using TombLib.Utils;

namespace TombLib.LevelData.Analysis;

/// <summary>
/// Finds the functions that the nodes of a level use and no node catalog has, as when an extension that brought them is missing.
/// </summary>
public static class MissingNodeFunctions
{
    /// <summary>Finds the functions of nodes that no catalog has. The game stops with an error where a script calls them.</summary>
    /// <param name="sets">The event sets.</param>
    /// <returns>The names, each once.</returns>
    public static List<string> Find(IEnumerable<EventSet> sets)
    {
        HashSet<string> known = ScriptingUtils.NodeFunctions.Select(static function => function.Signature).ToHashSet();

        // Without any catalog, each function would be missing, and there is another warning for that.
        if (known.Count == 0)
            return [];

        return sets.SelectMany(static set => set.Events.Values)
            .Where(static script => script.Mode == EventSetMode.NodeEditor)
            .SelectMany(static script => TriggerNode.LinearizeNodes(script.Nodes))
            .Select(static node => node.Function)
            .Where(function => !string.IsNullOrEmpty(function) && !known.Contains(function))
            .Distinct()
            .ToList();
    }
}
