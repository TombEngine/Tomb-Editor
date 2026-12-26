#nullable enable

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TombLib.AgentGuides;
using TombLib.LevelData;

namespace TombEditor.Commands.LevelGuide;

/// <summary>A guide for agents that is written once for every engine and read by each engine without what counts only for the others.</summary>
/// <remarks>
/// <para>
/// An entry is a list item, a row of a table or a heading (<c>## </c> or <c>### </c>). One that starts with engines in square brackets, such as <c>- [TR4, TRNG] </c>, counts only for these:
/// <see cref="Of"/> leaves it out for every other engine and takes the brackets away for these. A heading that is left out takes everything below it along, up to the next heading of its level or
/// a higher one. The names are those of <see cref="TRVersion.Game"/>, where <c>TRNG</c> stands for the Community Edition too and <c>TRX</c> for TR1X, TR2X and TR3X. An entry without brackets counts
/// for every engine.
/// </para>
/// </remarks>
public sealed class EngineMarkedText
{
    // The start of an entry, with the engines it counts for.
    private static readonly Regex s_entry = new(@"^(?<start>#{2,3} |- |\| )(?:\[(?<engines>[^\]]+)\] )?", RegexOptions.CultureInvariant);

    private readonly string _text;
    private readonly ConcurrentDictionary<TRVersion.Game, GuideText> _byEngine = new();

    /// <summary>Makes a guide of a text.</summary>
    /// <param name="text">The text, in Markdown, with the engines of an entry in square brackets.</param>
    public EngineMarkedText(string text)
        => _text = text.ReplaceLineEndings("\n");

    /// <summary>Gets the guide for an engine.</summary>
    /// <param name="game">The game version.</param>
    /// <returns>The text with only the entries that count for the engine.</returns>
    /// <exception cref="FormatException">An entry names an engine that there is not.</exception>
    public GuideText Of(TRVersion.Game game)
        => _byEngine.GetOrAdd(game, key => new GuideText(Render(key)));

    private string Render(TRVersion.Game game)
    {
        var text = new StringBuilder(_text.Length);
        bool counts = true;
        bool isAfterEmptyLine = false;

        // The level of the heading that is left out with everything below it, or 0.
        int leftOut = 0;

        foreach (string line in _text.TrimEnd('\n').Split('\n'))
        {
            // An indented line goes on with the entry above it.
            if (line.StartsWith("  ", StringComparison.Ordinal))
            {
                if (counts && leftOut == 0)
                {
                    text.Append(line).Append('\n');
                    isAfterEmptyLine = false;
                }

                continue;
            }

            Match entry = s_entry.Match(line);
            string start = entry.Groups["start"].Value;
            int level = start.StartsWith('#') ? start.Length - 1 : 0;

            if (leftOut > 0 && (level == 0 || level > leftOut))
                continue;

            Group engines = entry.Groups["engines"];

            counts = !engines.Success || EnginesOf(engines.Value).Contains(game);
            leftOut = counts ? 0 : level;

            // What is left out between two empty lines leaves only one of them.
            if (!counts || (line.Length == 0 && isAfterEmptyLine))
                continue;

            text.Append(engines.Success ? start + line[entry.Length..] : line).Append('\n');
            isAfterEmptyLine = line.Length == 0;
        }

        return text.ToString();
    }

    private static IEnumerable<TRVersion.Game> EnginesOf(string names)
    {
        return names.Split(", ").SelectMany(static name => name switch
        {
            "TRNG" => [TRVersion.Game.TRNG, TRVersion.Game.TRNGCE],
            "TRX" => [TRVersion.Game.TR1X, TRVersion.Game.TR2X, TRVersion.Game.TR3X],
            _ when Enum.TryParse(name, out TRVersion.Game game) => new[] { game },
            _ => throw new FormatException($"The guide names an engine that it does not know: {name}.")
        });
    }
}
