#nullable enable

using System;
using TombLib.AgentGuides;

namespace TombEditor.Commands.LevelGuide;

/// <summary>
/// The guide for agents on playing a level in the real game without disturbing the user, with the scripts for it. It is written in <c>docs/play-test-guide.md</c> and built into the program.
/// </summary>
public static class PlayTestGuide
{
    private const string ResourceName = "TombEditor.Commands.LevelGuide.play-test-guide.md";

    private static readonly Lazy<GuideText> s_embedded = new(static () => GuideText.OfResource(typeof(PlayTestGuide).Assembly, ResourceName));

    /// <summary>Gets the guide that the program carries.</summary>
    public static GuideText Embedded
        => s_embedded.Value;
}
