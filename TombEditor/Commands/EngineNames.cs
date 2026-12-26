#nullable enable

using System;
using System.Linq;
using TombLib.LevelData.Engines;

namespace TombEditor.Commands;

/// <summary>The engines that can do something, for the messages that say where a value has an effect.</summary>
internal static class EngineNames
{
    /// <summary>Names the engines whose specs answer a question with yes.</summary>
    /// <param name="can">The question.</param>
    /// <returns>The names, such as <c>TR4, TRNG and Tomb Engine</c>.</returns>
    public static string Where(Func<EngineSpec, bool> can)
    {
        string[] names = [.. EngineSpec.All.Where(can).Select(static engine => engine.Name)];

        return names.Length < 2 ? string.Concat(names) : $"{string.Join(", ", names[..^1])} and {names[^1]}";
    }
}
