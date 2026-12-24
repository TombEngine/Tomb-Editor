#nullable enable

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

    /// <summary>Says what the engine makes of an extra value that has no room.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="trigger">The trigger.</param>
    /// <returns>A sentence, or <see langword="null"/> when the extra value fits or the trigger has none.</returns>
    public static string? DescribeMisread(LevelSettings settings, TriggerInstance trigger)
    {
        if (!settings.Engine.Triggers.HasExtraValue || trigger.TriggerType == TriggerType.ConditionNg || trigger.TargetType is not (TriggerTargetType.FlipEffect or TriggerTargetType.ActionNg)
            || trigger.Extra is not TriggerParameterUshort { Key: > MaxValue } extra)
        {
            return null;
        }

        string lost = (extra.Key & EndOfSector) != 0 ? " and leaves out the triggers that follow it in its sector" : string.Empty;

        // A negative value is stored in all 16 bits.
        return $"The extra value of the trigger '{trigger}' is {unchecked((short)extra.Key)}, but {settings.Engine.Name} reads it as {extra.Key & MaxValue}{lost}: it has room for a number from 0 to {MaxValue}.";
    }
}
