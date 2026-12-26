#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.Objects;
using TombLib.LevelData;
using TombLib.LevelData.Triggers;

namespace TombEditor.Commands.Triggers;

/// <summary>What one parameter of a trigger takes.</summary>
/// <param name="Name">The parameter.</param>
/// <param name="Unused">Whether the parameter is unused.</param>
/// <param name="Numbers">Whether it takes a number.</param>
/// <param name="AnyNumber">Whether it takes any number up to a limit.</param>
/// <param name="MinNumber">The lowest number it keeps.</param>
/// <param name="MaxNumber">The highest number it keeps.</param>
/// <param name="Choices">The number of numbers in its lists.</param>
/// <param name="Objects">The kinds of object it can name.</param>
/// <param name="Rooms">Whether it can name a room.</param>
/// <param name="EventSets">The list of event sets whose names it takes.</param>
public sealed record TriggerParameterInfo(
    [property: Description("The parameter: target, timer, extra or plugin.")] TriggerParameterName Name,
    [property: Description("Whether the parameter is unused for this trigger and target type: leave it out. The timer and the extra of a flip effect (TR4 and TRNG) need the target of the question first, and the target and the extra of a TRNG action or condition its timer.")] bool Unused,
    [property: Description("Whether the parameter takes a number.")] bool Numbers,
    [property: Description("Whether it takes any number from minNumber to maxNumber, and not only the numbers of its list.")] bool AnyNumber,
    [property: Description("The lowest number that the parameter keeps when it takes any number: -128 for a timer, as in the trigger window of the editor, and 0 for the others; null otherwise.")] int? MinNumber,
    [property: Description("The highest number that the parameter keeps when it takes any number (the level compiler keeps 10 bits of a target and 8 bits of a timer or an extra); null otherwise.")] int? MaxNumber,
    [property: Description("How many numbers its lists hold (ask with choices to read them page by page); 0 when it has no list, null when a list could not be read (a list of script strings needs the language file of the script folder).")] int? Choices,
    [property: Description("The kinds of object that the parameter can name: moveable, static, camera, sink or flybyCamera; empty when it names no object.")] IReadOnlyList<TriggerObjectKind> Objects,
    [property: Description("Whether the parameter can name a room.")] bool Rooms,
    [property: Description("Whether the parameter takes the name of a volume or a global event set; null when it takes no name.")] TriggerEventSetKind? EventSets);

/// <summary>A number of the list of a parameter of a trigger.</summary>
/// <param name="Number">The number.</param>
/// <param name="Name">The words for it.</param>
public sealed record TriggerChoiceEntry(
    [property: Description("The number to pass as the value of the parameter.")] int Number,
    [property: Description("The words that the trigger window of the editor shows for the number.")] string Name);

/// <summary>A page of the list of numbers of a parameter of a trigger.</summary>
/// <param name="Parameter">The parameter.</param>
/// <param name="Choices">The numbers of the page.</param>
/// <param name="Total">The number of numbers that match the filter.</param>
/// <param name="Offset">The position of the first number of the page.</param>
/// <param name="Remaining">The number of numbers after the page.</param>
public sealed record TriggerChoicePage(
    [property: Description("The parameter whose numbers these are.")] TriggerParameterName Parameter,
    [property: Description("The numbers of this page, from the lowest.")] IReadOnlyList<TriggerChoiceEntry> Choices,
    [property: Description("The number of numbers of the list that match the filter, on all pages.")] int Total,
    [property: Description("The position of the first number of this page among the matches, from 0.")] int Offset,
    [property: Description("The number of matches after this page; ask again with a larger offset to read them.")] int Remaining);

/// <summary>What the parameters of a trigger take for one target type, in short words.</summary>
/// <param name="TargetType">The target type.</param>
/// <param name="Target">What the target takes.</param>
/// <param name="Timer">What the timer takes.</param>
/// <param name="Extra">What the extra parameter takes.</param>
/// <param name="Plugin">What the plugin takes.</param>
public sealed record TriggerTargetTypeInfo(
    [property: Description("The target type.")] TriggerTargetType TargetType,
    [property: Description("What the target takes: a number with its range, one number of a list, an object with its kinds, a room, the name of an event set, or nothing (leave it out).")] string Target,
    [property: Description("What the timer takes, in the same words.")] string Timer,
    [property: Description("What the extra parameter takes, in the same words; null when it takes nothing.")] string? Extra,
    [property: Description("What the plugin takes, in the same words; null when the target type uses no plugin.")] string? Plugin);

/// <summary>What <c>triggers.options</c> answers.</summary>
/// <param name="Engine">The game version of the level.</param>
/// <param name="Types">The trigger types of the level.</param>
/// <param name="Type">The trigger type that the answer is about.</param>
/// <param name="TargetTypes">The target types of that trigger type.</param>
/// <param name="Overview">What each target type takes.</param>
/// <param name="TargetType">The target type that the parameters are about.</param>
/// <param name="Parameters">What each parameter takes.</param>
/// <param name="Choices">The page of numbers that was asked for.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record TriggerOptionsResult(
    [property: Description("The game version of the level, which decides the trigger and target types.")] TRVersion.Game Engine,
    [property: Description("The trigger types that the level has.")] IReadOnlyList<TriggerType> Types,
    [property: Description("The trigger type that the target types and the parameters are about.")] TriggerType Type,
    [property: Description("The target types that this trigger type has in the level.")] IReadOnlyList<TriggerTargetType> TargetTypes,
    [property: Description("What the parameters take for each of these target types, in short words, when no target type was asked; empty otherwise.")] IReadOnlyList<TriggerTargetTypeInfo> Overview,
    [property: Description("The target type that the parameters are about, or null when none was asked.")] TriggerTargetType? TargetType,
    [property: Description("What the target, the timer, the extra and the plugin take for the trigger type and the target type; empty when no target type was asked.")] IReadOnlyList<TriggerParameterInfo> Parameters,
    [property: Description("The page of numbers of the parameter that was asked with choices, or null.")] TriggerChoicePage? Choices,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>What <c>triggers.add</c> and <c>triggers.edit</c> answer.</summary>
/// <param name="Trigger">The trigger with its address.</param>
/// <param name="Changed">The names of what changed.</param>
/// <param name="Notes">What the agent should know about the trigger.</param>
public sealed record TriggerResult(
    [property: Description("The trigger as triggers.list shows it: its room, index, sectors and the fingerprint of the object list of its room (the address for the next command), and its type, target and parameters.")] TriggerEntry Trigger,
    [property: Description("The names of what changed (area, type, targetType, target, timer, extra, plugin, oneShot, codeBits); empty when the trigger already had the values given, and then no undo step was made.")] IReadOnlyList<string> Changed,
    [property: Description("What the agent should know about the trigger, in plain words: sectors of its area that are walls, a script id that the trigger gave its target (TRNG), a switch, key or pickup trigger whose target is not the switch, the hole or the item that the sector waits for, and the like; empty when nothing.")] IReadOnlyList<string> Notes);
