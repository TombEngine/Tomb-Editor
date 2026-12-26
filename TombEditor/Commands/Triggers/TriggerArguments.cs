#nullable enable

using System.ComponentModel;
using TombEditor.Commands.Objects;
using TombLib.LevelData;

namespace TombEditor.Commands.Triggers;

/// <summary>The parameters of a trigger.</summary>
public enum TriggerParameterName
{
    /// <summary>The target.</summary>
    Target,

    /// <summary>The timer.</summary>
    Timer,

    /// <summary>The extra parameter.</summary>
    Extra,

    /// <summary>The plugin.</summary>
    Plugin
}

/// <summary>A value of a parameter of a trigger: exactly one of a number, a text, an object or a room.</summary>
/// <param name="Number">A number.</param>
/// <param name="Text">A text: the name of an event set.</param>
/// <param name="Object">An object.</param>
/// <param name="Room">A room.</param>
public sealed record TriggerValue(
    [property: Description("A number: a flip group, a flip effect, a timer in seconds, a sound, a secret number and so on. triggers.options says from which number to which number the parameter goes; only a timer can be negative.")] int? Number = null,
    [property: Description("The name of an event set, for the target of a volumeEvent or globalEvent trigger (Tomb Engine); eventSets.list lists the names.")] string? Text = null,
    [property: Description("An object, by its room, index and fingerprint from objects.list or another list, or by its script id or Lua name: a moveable, a camera, a sink, a flyby camera or a static mesh, as triggers.options says.")] ObjectTarget? Object = null,
    [property: Description("The slot of a room, for the TRNG parameters that name a room.")] int? Room = null);

/// <summary>The arguments of <c>triggers.options</c>.</summary>
/// <param name="Type">The trigger type to ask about.</param>
/// <param name="TargetType">The target type to ask about.</param>
/// <param name="Target">The target number, which the timer of a flip effect depends on.</param>
/// <param name="Timer">The timer number, which the target of a TRNG action or condition depends on.</param>
/// <param name="Plugin">The TRNG plugin whose lists to answer.</param>
/// <param name="Choices">The parameter whose list of numbers to answer.</param>
/// <param name="Filter">Only choices whose words contain this text.</param>
/// <param name="Offset">How many choices to skip.</param>
/// <param name="Limit">The most choices to answer.</param>
public sealed record TriggerOptionsArguments(
    [property: Description("The trigger type to ask about; without it, trigger.")] TriggerType? Type = null,
    [property: Description("The target type to ask about; without it the answer tells in overview what every target type of the trigger type takes.")] TriggerTargetType? TargetType = null,
    [property: Description("The target number of a flip effect, whose timer depends on it (TR4 and TRNG).")] int? Target = null,
    [property: Description("The timer number of a TRNG action or condition, whose target depends on it.")] int? Timer = null,
    [property: Description("The number of the TRNG plugin whose flip effects, actions and conditions to answer, as choices plugin lists them; without it, or with 0, those of TRNG itself. TRNG only.")] int? Plugin = null,
    [property: Description("The parameter whose list of numbers to answer, page by page: target, timer, extra or plugin. Without it no list is answered, only how long each list is.")] TriggerParameterName? Choices = null,
    [property: Description("Only choices whose words contain this text, ignoring case.")] string? Filter = null,
    [property: Description("How many choices to skip, from 0. For the next page, pass the offset of the previous answer plus the number of its choices.")] int Offset = 0,
    [property: Description("The most choices to answer, from 1 to 200; 50 by default.")] int Limit = AnswerPage.DefaultLimit);

/// <summary>The arguments of <c>triggers.add</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Area">The sectors that the trigger covers.</param>
/// <param name="Type">The trigger type.</param>
/// <param name="TargetType">The target type.</param>
/// <param name="Target">The target.</param>
/// <param name="Timer">The timer.</param>
/// <param name="Extra">The extra parameter.</param>
/// <param name="Plugin">The TRNG plugin.</param>
/// <param name="OneShot">Whether the trigger works once.</param>
/// <param name="CodeBits">The five activation bits.</param>
public sealed record AddTriggerArguments(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sectors that the trigger covers, in the coordinates of the room; Lara sets it off on any of them.")] SectorRect Area,
    [property: Description("What sets the trigger off: trigger (Lara enters the sector), pad (Lara stands on it), switch, key, pickup, heavy (an object enters), antipad, combat, dummy, antitrigger, heavySwitch, heavyAntitrigger, monkey, skeleton, tightRope, crawl, climb, conditionNg. triggers.options lists the types of the level. A sector has one type, which its setup trigger gives: the oldest trigger of a switch, key, pickup, heavy or conditionNg type on it, or the oldest trigger when it has none of these; the other triggers of the sector only add their action.")] TriggerType Type,
    [property: Description("What the trigger acts on: object, camera, sink, flipMap, flipOn, flipOff, target, finishLevel, playAudio, flipEffect, secret, flyByCamera, volumeEvent, globalEvent and the TRNG kinds. triggers.options lists the target types of the level and what each parameter takes.")] TriggerTargetType TargetType,
    [property: Description("The target: an object for object, camera, sink, target and flyByCamera; a number for flipMap, flipOn and flipOff (the flip group), flipEffect (the effect), playAudio (the track), secret (the number of the secret) and finishLevel; the name of an event set for volumeEvent and globalEvent.")] TriggerValue? Target = null,
    [property: Description("The timer. For an object, a number from -128 to 255: the seconds it stays on (0 for always), or with a negative number the seconds before it starts; the games read a number above 127 as a negative one. For a camera, the seconds it holds, from 0. For a volumeEvent or globalEvent, the event to run (as triggers.options lists). A sector has one timer, that of its setup trigger (see type); a camera and an event keep their own. Left out, 0 where the parameter takes a number.")] TriggerValue? Timer = null,
    [property: Description("The extra parameter of a TRNG flip effect, action or condition; left out, 0 where it takes a number.")] TriggerValue? Extra = null,
    [property: Description("The TRNG plugin whose flip effects, actions and conditions the trigger uses; left out, TRNG itself. TRNG only.")] TriggerValue? Plugin = null,
    [property: Description("Whether the trigger works only once. Not for volumeEvent and globalEvent triggers. A sector has one value, that of its setup trigger (see type); a camera and a flyByCamera keep their own.")] bool OneShot = false,
    [property: Description("The five activation code bits as a number from 0 to 31 (bit 0 is the first); an object starts when all five bits that its triggers set are on. A sector has one set of bits, that of its setup trigger (see type), so triggers with different bits need sectors of their own. 31 by default.")] int CodeBits = 31);

/// <summary>The arguments of <c>triggers.edit</c>.</summary>
/// <param name="Trigger">The trigger.</param>
/// <param name="Area">The new sectors.</param>
/// <param name="Type">The new trigger type.</param>
/// <param name="TargetType">The new target type.</param>
/// <param name="Target">The new target.</param>
/// <param name="Timer">The new timer.</param>
/// <param name="Extra">The new extra parameter.</param>
/// <param name="Plugin">The new TRNG plugin.</param>
/// <param name="OneShot">Whether the trigger works once.</param>
/// <param name="CodeBits">The five activation bits.</param>
public sealed record EditTriggerArguments(
    [property: Description("The trigger: its room, index and fingerprint from triggers.list or objects.list.")] ObjectTarget Trigger,
    [property: Description("The new sectors of the trigger in its room, in the coordinates of the room; left out, the sectors stay.")] SectorRect? Area = null,
    [property: Description("The new trigger type; left out, it stays. A sector has one type, which its setup trigger gives: the oldest trigger of a switch, key, pickup, heavy or conditionNg type on it, or the oldest trigger when it has none of these.")] TriggerType? Type = null,
    [property: Description("The new target type; left out, it stays. A parameter that the new type does not take is cleared or set to 0.")] TriggerTargetType? TargetType = null,
    [property: Description("The new target; left out, it stays when it still fits.")] TriggerValue? Target = null,
    [property: Description("The new timer, a number from -128 to 255 where triggers.options lists none (see triggers.add); left out, it stays when it still fits. A sector has one timer, that of its setup trigger (see type); a camera and an event keep their own.")] TriggerValue? Timer = null,
    [property: Description("The new extra parameter (TRNG); left out, it stays when it still fits.")] TriggerValue? Extra = null,
    [property: Description("The new TRNG plugin; left out, it stays.")] TriggerValue? Plugin = null,
    [property: Description("Whether the trigger works only once; left out, it stays. A sector has one value, that of its setup trigger (see type); a camera and a flyByCamera keep their own.")] bool? OneShot = null,
    [property: Description("The five activation code bits as a number from 0 to 31; left out, they stay. A sector has one set of bits, that of its setup trigger (see type).")] int? CodeBits = null);
