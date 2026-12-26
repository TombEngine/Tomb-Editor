#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.NG;

namespace TombLib.LevelData.Triggers;

/// <summary>
/// What the four parameters of a trigger take, for a trigger type and a target type in a level. The ranges are those of the trigger window of the editor (<see cref="NgParameterInfo"/>); the
/// target range of a TRNG action or condition depends on the timer, and the timer range of a flip effect on the target, so the current values are part of the question.
/// </summary>
/// <remarks>
/// A parameter that takes any number keeps only the bits that the level compilers write: the target keeps 10 bits (0 to 1023) and the timer and the extra 8 bits (0 to 255, or -128 to 127 for a timer that the game reads with a sign). Both the classic
/// compiler (<c>LevelData/Compilers/FloorData.cs</c>, which calls <c>TriggerParameterEncoder.Encode</c> of <c>LevelData/Compilers/Objects/TriggerParameterEncoder.cs</c> with the masks <c>0x3ff</c>
/// and <c>0xff</c>) and the Tomb Engine compiler (<c>LevelData/Compilers/TombEngine/FloorData.cs</c>, <c>_fdFunctionMask</c> and <c>_fdTimerMask</c>) mask them so. The numbers of the TRNG lists use the full 16 bits.
/// </remarks>
/// <param name="Target">What the target takes.</param>
/// <param name="Timer">What the timer takes.</param>
/// <param name="Extra">What the extra parameter takes (the NG engines only).</param>
/// <param name="Plugin">What the plugin takes (the NG engines only).</param>
public sealed record TriggerSlots(TriggerSlot Target, TriggerSlot Timer, TriggerSlot Extra, TriggerSlot Plugin)
{
    /// <summary>The highest number that a target keeps when it takes any number.</summary>
    public const int TargetLimit = 0x3ff;

    /// <summary>The highest number that a timer or an extra parameter keeps when it takes any number.</summary>
    public const int TimerLimit = 0xff;

    /// <summary>The lowest number that a timer keeps when it takes any number. The game counts from it up to 0 before it turns the object on.</summary>
    public const int TimerMinimum = sbyte.MinValue;

    /// <summary>Lists the trigger types that a level has, as the trigger window offers them.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="existing">The trigger as the level has it, when one is changed: it keeps a type that a new trigger is not offered.</param>
    /// <returns>The trigger types.</returns>
    public static IReadOnlyList<TriggerType> TypesOf(LevelSettings settings, TriggerInstance? existing = null)
        => [.. NgParameterInfo.GetTriggerTypeRange(settings, existing).Distinct()];

    /// <summary>Lists the target types that a trigger type has in a level, as the trigger window offers them.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="type">The trigger type.</param>
    /// <param name="existing">The trigger as the level has it, when one is changed: it keeps a target type that a new trigger is not offered.</param>
    /// <returns>The target types.</returns>
    public static IReadOnlyList<TriggerTargetType> TargetTypesOf(LevelSettings settings, TriggerType type, TriggerInstance? existing = null)
        => [.. NgParameterInfo.GetTargetTypeRange(settings, type, existing).Distinct()];

    /// <summary>Tells what the parameters of a trigger take.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="type">The trigger type.</param>
    /// <param name="targetType">The target type.</param>
    /// <param name="target">The target that the trigger has or will have, which the range of the timer of a flip effect depends on.</param>
    /// <param name="timer">The timer that the trigger has or will have, which the range of the target of a TRNG action or condition depends on.</param>
    /// <param name="plugin">The TRNG plugin of the trigger, or <see langword="null"/> for the parameters of TRNG itself.</param>
    /// <param name="existing">The trigger as the level has it, when one is changed: it keeps a target that a new trigger is not offered.</param>
    /// <returns>What each parameter takes.</returns>
    public static TriggerSlots For(
        LevelSettings settings,
        TriggerType type,
        TriggerTargetType targetType,
        ITriggerParameter? target,
        ITriggerParameter? timer,
        ITriggerParameter? plugin,
        TriggerInstance? existing = null)
    {
        NgParameterRange extra = NgParameterInfo.GetExtraRange(settings, type, targetType, target, timer, plugin, out _);
        NgParameterRange plugins = settings.Engine.Triggers.HasPlugins ? NgParameterInfo.GetPluginRange(settings) : new NgParameterRange(NgParameterKind.Empty);

        return new TriggerSlots(
            new TriggerSlot(NgParameterInfo.GetTargetRange(settings, type, targetType, timer, plugin, existing), TargetLimit),
            new TriggerSlot(NgParameterInfo.GetTimerRange(settings, type, targetType, target, plugin), TimerLimit, TimerMinimum),
            new TriggerSlot(extra, TimerLimit),
            new TriggerSlot(plugins, byte.MaxValue));
    }

    /// <summary>Tells whether a trigger is complete and valid in a level, as the trigger window checks it when the user confirms it.</summary>
    /// <param name="settings">The settings of the level.</param>
    /// <param name="trigger">The trigger.</param>
    /// <returns><see langword="true"/> when the window would accept the trigger without a warning.</returns>
    public static bool IsValid(LevelSettings settings, TriggerInstance trigger)
        => NgParameterInfo.TriggerIsValid(settings, trigger);
}
