using System;
using System.Collections.Generic;

namespace TombLib.Workbench.Settings;

/// <summary>
/// The names of the levels of the log that a setting can have, which are the ones of NLog.
/// </summary>
public static class LogLevelNames
{
    private static readonly string[] s_all = ["Trace", "Debug", "Info", "Warn", "Error", "Fatal", "Off"];

    /// <summary>Gets the names, from the most to the least verbose.</summary>
    public static IReadOnlyList<string> All => s_all;

    /// <summary>Finds the name that a stored value stands for, whatever its case.</summary>
    /// <param name="value">The stored value.</param>
    /// <returns>The name as the list has it, or <see langword="null"/> when the value names no level.</returns>
    public static string? Find(string? value)
        => Array.Find(s_all, name => string.Equals(name, value, StringComparison.OrdinalIgnoreCase));
}
