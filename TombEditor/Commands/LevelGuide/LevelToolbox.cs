#nullable enable

using System;
using TombLib.AgentGuides;
using TombLib.LevelData;

namespace TombEditor.Commands.LevelGuide;

/// <summary>
/// The toolbox for agents: what to take for which wish, with the command and the place in the guides that tells the rest. It is written in <c>docs/level-toolbox.md</c> and built
/// into the program. An entry can count for some engines only (<see cref="EngineMarkedText"/>).
/// </summary>
public sealed class LevelToolbox
{
    /// <summary>The name of the toolbox in the resources of the program.</summary>
    public const string ResourceName = "TombEditor.Commands.LevelGuide.level-toolbox.md";

    private static readonly Lazy<LevelToolbox> s_embedded = new(static () => new LevelToolbox(GuideText.OfResource(typeof(LevelToolbox).Assembly, ResourceName).Whole));

    private readonly EngineMarkedText _text;

    /// <summary>Makes a toolbox of a text.</summary>
    /// <param name="text">The text, in Markdown, with the engines of an entry in square brackets.</param>
    public LevelToolbox(string text)
        => _text = new EngineMarkedText(text);

    /// <summary>Gets the toolbox that the program carries.</summary>
    public static LevelToolbox Embedded
        => s_embedded.Value;

    /// <summary>Gets the toolbox for an engine.</summary>
    /// <param name="game">The game version.</param>
    /// <returns>The text with only the entries that count for the engine.</returns>
    /// <exception cref="FormatException">An entry names an engine that there is not.</exception>
    public GuideText Of(TRVersion.Game game)
        => _text.Of(game);
}
