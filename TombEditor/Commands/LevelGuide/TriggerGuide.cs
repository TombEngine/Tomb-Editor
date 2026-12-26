#nullable enable

using System;
using TombLib.AgentGuides;

namespace TombEditor.Commands.LevelGuide;

/// <summary>
/// The guide for agents on triggers and currents: the types and targets, several triggers on one sector, and the usual setups. It is written in <c>docs/trigger-guide.md</c> and built into the
/// program. Each engine reads only what counts for it (<see cref="EngineMarkedText"/>).
/// </summary>
public static class TriggerGuide
{
    private const string ResourceName = "TombEditor.Commands.LevelGuide.trigger-guide.md";

    private static readonly Lazy<EngineMarkedText> s_embedded = new(static () => new EngineMarkedText(GuideText.OfResource(typeof(TriggerGuide).Assembly, ResourceName).Whole));

    /// <summary>Gets the guide that the program carries.</summary>
    public static EngineMarkedText Embedded
        => s_embedded.Value;
}
