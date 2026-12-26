#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Serialization;
using TombLib.LevelData;

namespace TombEditor.Commands.Placeables;

/// <summary>The arguments of <c>placeables.describe</c>.</summary>
/// <param name="Slots">The names or the ids of the slots to describe, or <see langword="null"/>.</param>
/// <param name="Wish">What the object should do, in a few words, or <see langword="null"/>.</param>
public sealed record PlaceableDescribeArguments(
    [property: Description("The slots to describe, at most 20: names such as \"FLAME_EMITTER\", as placeables.list gives them, or item ids such as \"121\". In a level of TR1 to TR3 and their TRX versions take the ids, because names repeat there.")] IReadOnlyList<string>? Slots = null,
    [property: Description("What you look for, in a few English words, for example \"fire\", \"moving floor\" or \"door with a key\". Answers the few objects that fit best. Not together with slots.")] string? Wish = null);

/// <summary>What is written about an object, or about a row of objects that work alike.</summary>
/// <param name="Names">The names of the slots.</param>
/// <param name="ItemIds">The ids of the slots.</param>
/// <param name="InWads">The ids of the slots that the loaded wads hold.</param>
/// <param name="Purpose">What the object is for.</param>
/// <param name="Brings">What it brings along.</param>
/// <param name="Needs">What it still needs.</param>
/// <param name="Stand">Whether Lara can stand on it.</param>
/// <param name="Ocb">What the OCB does.</param>
/// <param name="Place">How to place it.</param>
public sealed record PlaceableDescription(
    [property: Description("The names of the slots that this counts for; \"NAME1 to 4\" is a row, \"*\" stands for any number.")] string Names,
    [property: Description("The item ids of these slots, such as \"121\" or \"133-137, 200\".")] string ItemIds,
    [property: Description("The ones of them that the loaded wads hold, or null when they hold none: then the wad needs the object first.")] string? InWads,
    [property: Description("What the object is for.")] string Purpose,
    [property: Description("What it brings along by itself, such as a sound or a light: do not add that again.")] string Brings,
    [property: Description("What it still needs to work.")] string Needs,
    [property: Description("Whether Lara can stand on it: yes or no, and when.")] string Stand,
    [property: Description("What its OCB does; left out when there is nothing to know.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Ocb = null,
    [property: Description("How to place it; left out when there is nothing to know.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Place = null);

/// <summary>A group of the handbook with the names of its objects.</summary>
/// <param name="Title">The title of the group.</param>
/// <param name="Objects">The names of the slots, one text for each entry.</param>
public sealed record PlaceableGroup(
    [property: Description("What the group is about.")] string Title,
    [property: Description("The names of the slots of the group, one text for each description.")] IReadOnlyList<string> Objects);

/// <summary>What <c>placeables.describe</c> answers.</summary>
/// <param name="Engine">The game version of the level.</param>
/// <param name="Objects">The descriptions.</param>
/// <param name="Notes">What there is to say about the slots without a description.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
/// <param name="Groups">The index, when nothing was asked for.</param>
public sealed record PlaceableDescribeResult(
    [property: Description("The game version of the level. Everything in the answer counts for this engine only.")] TRVersion.Game Engine,
    [property: Description("The descriptions: in the order of the slots, or for a wish the best match first.")] IReadOnlyList<PlaceableDescription> Objects,
    [property: Description("The slots that have no description and why, or that nothing fits the wish; empty when there is nothing to say.")] IReadOnlyList<string> Notes,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint,
    [property: Description("Without slots and wish: every object that is described, by group; else left out.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<PlaceableGroup>? Groups = null);

/// <summary>What there is to know about an object that was just placed.</summary>
/// <param name="Brings">What it brings along.</param>
/// <param name="Needs">What it still needs.</param>
/// <param name="Stand">Whether Lara can stand on it, or <see langword="null"/> when it is a plain no.</param>
public sealed record PlacedObjectHint(
    [property: Description("What the object brings along by itself, such as a sound or a light: do not add that again.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Brings = null,
    [property: Description("What the object still needs to work.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Needs = null,
    [property: Description("Whether Lara can stand on the object, where one could think otherwise.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? Stand = null);
