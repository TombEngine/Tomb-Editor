#nullable enable

using System;
using TombLib.AgentGuides;

namespace TombEditor.Commands.LevelGuide;

/// <summary>
/// The guide for agents on triggers, volumes and currents: the types and targets, several triggers on one sector, and the usual setups. It is written in <c>docs/trigger-guide.md</c> and built into the program.
/// </summary>
public static class TriggerGuide
{
    private const string ResourceName = "TombEditor.Commands.LevelGuide.trigger-guide.md";

    private static readonly Lazy<GuideText> s_embedded = new(static () => GuideText.OfResource(typeof(TriggerGuide).Assembly, ResourceName));

    /// <summary>Gets the guide that the program carries.</summary>
    public static GuideText Embedded
        => s_embedded.Value;
}
