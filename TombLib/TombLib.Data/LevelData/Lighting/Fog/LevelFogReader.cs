#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.LevelData.Engines;

namespace TombLib.LevelData.Lighting.Fog;

/// <summary>Reads the fog of a level from the script of its game. Nothing is run, so only values that stand in the script are found.</summary>
public static class LevelFogReader
{
    // The folders of the game flows of TRX: its own one, and the one of the newer versions with a folder for each game.
    private static readonly string[] s_trxFolders = ["cfg", "games"];

    private static readonly EnumerationOptions s_anyCase = new() { MatchCasing = MatchCasing.CaseInsensitive };
    private static readonly EnumerationOptions s_below = new() { MatchCasing = MatchCasing.CaseInsensitive, RecurseSubdirectories = true, MaxRecursionDepth = 3 };

    /// <summary>Reads the fog.</summary>
    /// <param name="query">The level and its game.</param>
    /// <returns>The fog. A script that is missing or damaged is told by <see cref="LevelFog.Source"/>, and is no error.</returns>
    public static LevelFog Read(LevelFogQuery query)
    {
        try
        {
            return query.Rules.Script switch
            {
                FogScript.Tr4Script or FogScript.TrngScript => ReadFirst(query, FindFiles(query.ExecutableDirectory, "script.dat", s_anyCase), ReadScriptDat),
                FogScript.TrxGameFlow => ReadFirst(query, FindTrxFiles(query), ReadTrx),
                FogScript.TombEngineGameFlow => ReadFirst(query, FindFiles(Path.Combine(query.GameDirectory, "Scripts"), "Gameflow.lua", s_anyCase), ReadTombEngine),
                _ => new LevelFog { Source = LevelFogSource.NotScripted }
            };
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return LevelFog.Unknown;
        }
    }

    // The first script that has the level counts.
    private static LevelFog ReadFirst(LevelFogQuery query, IEnumerable<string> files, Func<LevelFogQuery, string, LevelFog> read)
    {
        LevelFog best = LevelFog.Unknown;

        foreach (string file in files)
        {
            LevelFog fog = read(query, file);

            if (fog.Source is LevelFogSource.Script or LevelFogSource.NotPlain)
                return fog;

            if (fog.Source == LevelFogSource.NoLevel)
                best = fog;
        }

        return best;
    }

    private static LevelFog ReadScriptDat(LevelFogQuery query, string file)
        => Tr4ScriptFog.Read(File.ReadAllBytes(file), query);

    private static LevelFog ReadTrx(LevelFogQuery query, string file)
        => TrxGameFlowFog.Read(File.ReadAllText(file), query);

    private static LevelFog ReadTombEngine(LevelFogQuery query, string file)
        => TombEngineGameFlowFog.Read(File.ReadAllText(file), query);

    // Several games of one engine can have levels of the same name. If the folder of a game has the level, only that game counts. A copy of a game flow in a folder below the one that is used comes last.
    private static IEnumerable<string> FindTrxFiles(LevelFogQuery query)
    {
        string[] files = [.. s_trxFolders.SelectMany(folder => FindFiles(Path.Combine(query.GameDirectory, folder), "*gameflow.json5", s_below))];
        string[] ofTheGame = [.. files.Where(file => query.LevelFilePath.StartsWith(Path.GetDirectoryName(file) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))];

        return (ofTheGame.Length > 0 ? ofTheGame : files).OrderBy(static file => file.Count(static letter => letter == Path.DirectorySeparatorChar));
    }

    private static IEnumerable<string> FindFiles(string folder, string pattern, EnumerationOptions options)
        => Directory.Exists(folder) ? Directory.EnumerateFiles(folder, pattern, options).Order(StringComparer.OrdinalIgnoreCase) : [];
}
