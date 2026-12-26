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

/// <summary>
/// The toolbox for agents: what to take for which wish, with the command and the place in the guides that tells the rest. It is written in <c>docs/level-toolbox.md</c> and built
/// into the program.
/// </summary>
/// <remarks>
/// <para>
/// An entry is a list item of the text. One that starts with engines in square brackets, such as <c>- [TR4, TRNG] </c>, counts only for these: <see cref="Of"/> leaves it out for every
/// other engine and takes the brackets away for these. The names are those of <see cref="TRVersion.Game"/>, where <c>TRNG</c> stands for the Community Edition too and <c>TRX</c> for TR1X,
/// TR2X and TR3X. An entry without brackets counts for every engine.
/// </para>
/// </remarks>
public sealed class LevelToolbox
{
    /// <summary>The name of the toolbox in the resources of the program.</summary>
    public const string ResourceName = "TombEditor.Commands.LevelGuide.level-toolbox.md";

    private static readonly Regex s_engines = new(@"^- \[(?<engines>[^\]]+)\] ", RegexOptions.CultureInvariant);

    private static readonly Lazy<LevelToolbox> s_embedded = new(static () => new LevelToolbox(GuideText.OfResource(typeof(LevelToolbox).Assembly, ResourceName).Whole));

    private readonly string _text;
    private readonly ConcurrentDictionary<TRVersion.Game, GuideText> _byEngine = new();

    /// <summary>Makes a toolbox of a text.</summary>
    /// <param name="text">The text, in Markdown, with the engines of an entry in square brackets.</param>
    public LevelToolbox(string text)
        => _text = text.ReplaceLineEndings("\n");

    /// <summary>Gets the toolbox that the program carries.</summary>
    public static LevelToolbox Embedded
        => s_embedded.Value;

    /// <summary>Gets the toolbox for an engine.</summary>
    /// <param name="game">The game version.</param>
    /// <returns>The text with only the entries that count for the engine.</returns>
    /// <exception cref="FormatException">An entry names an engine that there is not.</exception>
    public GuideText Of(TRVersion.Game game)
        => _byEngine.GetOrAdd(game, key => new GuideText(Render(key)));

    private string Render(TRVersion.Game game)
    {
        var text = new StringBuilder(_text.Length);
        bool counts = true;

        foreach (string line in _text.TrimEnd('\n').Split('\n'))
        {
            // An indented line goes on with the entry above it.
            if (line.StartsWith("  ", StringComparison.Ordinal))
            {
                if (counts)
                    text.Append(line).Append('\n');

                continue;
            }

            Match engines = s_engines.Match(line);
            counts = !engines.Success || EnginesOf(engines.Groups["engines"].Value).Contains(game);

            if (counts)
                text.Append(engines.Success ? "- " + line[engines.Length..] : line).Append('\n');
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
            _ => throw new FormatException($"The toolbox names an engine that it does not know: {name}.")
        });
    }
}
