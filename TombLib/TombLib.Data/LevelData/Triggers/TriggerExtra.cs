#nullable enable

using TombLib.LevelData.Analysis;

namespace TombLib.LevelData.Triggers;

/// <summary>
/// The extra value of a TRNG flip effect or action in the level file. Its word has seven bits for it; the bit above them ends the triggers of the sector. A larger extra value is still written as it
/// is, so the engine reads another one, and may lose the triggers behind it.
/// </summary>
public static class TriggerExtra
{
    /// <summary>The largest extra value that a flip effect and an action have room for.</summary>
    public const int MaxValue = 0x7F;

    private const int EndOfSector = 0x80;

    private static readonly FindingFormat s_misread = new("Triggers.ExtraMisread", "The extra value of the trigger '{0}' is {1}, but {2} reads it as {3}: it has room for a number from 0 to {4}.");
    private static readonly FindingFormat s_misreadAndCut = new("Triggers.ExtraMisreadAndCut", "The extra value of the trigger '{0}' is {1}, but {2} reads it as {3} and leaves out the triggers that follow it in its sector: it has room for a number from 0 to {4}.") { Kind = "Triggers.ExtraMisread" };

    /// <summary>Says what the engine makes of an extra value that has no room.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="trigger">The trigger.</param>
    /// <returns>A sentence, or <see langword="null"/> when the extra value fits or the trigger has none.</returns>
    public static FindingText? DescribeMisread(LevelSettings settings, TriggerInstance trigger)
    {
        if (!settings.Engine.Triggers.HasExtraValue || trigger.TriggerType == TriggerType.ConditionNg || trigger.TargetType is not (TriggerTargetType.FlipEffect or TriggerTargetType.ActionNg)
            || trigger.Extra is not TriggerParameterUshort { Key: > MaxValue } extra)
        {
            return null;
        }

        FindingFormat format = (extra.Key & EndOfSector) != 0 ? s_misreadAndCut : s_misread;

        // A negative value is stored in all 16 bits.
        return format.With(trigger, unchecked((short)extra.Key), settings.Engine.Name, extra.Key & MaxValue, MaxValue);
    }
}
