#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombLib.Workbench.AgentBridge;

namespace WadTool.Commands;

/// <summary>The arguments of <c>wad.convertToTombEngine</c>.</summary>
/// <param name="DiscardUnsavedChanges">Whether the unsaved changes of the destination may be dropped.</param>
public sealed record ConvertWadArguments(
    [property: Description("Whether the converted wad may replace a destination wad that has unsaved changes, which are lost. Ask the user first, or save them with wad.save. Without it such a destination refuses the command.")] bool DiscardUnsavedChanges = false);

/// <summary>What <c>wad.convertToTombEngine</c> answers.</summary>
/// <param name="Wad">The converted wad.</param>
/// <param name="LeftOut">The objects that were left out.</param>
/// <param name="Overwritten">The objects that another one replaced.</param>
/// <param name="Warnings">What else was not converted.</param>
public sealed record ConvertWadResult(
    [property: Description("The converted wad, which is the destination now. It has no file: save it with wad.save and a path.")] WadSummary Wad,
    [property: Description("The objects of the older wad, by its slots, that have no slot in Tomb Engine and were left out.")] IReadOnlyList<WadObjectSummary> LeftOut,
    [property: Description("The objects of the older wad whose slot in Tomb Engine another object of it took too, so they were lost; empty when there are none.")] IReadOnlyList<WadObjectSummary> Overwritten,
    [property: Description("What else the conversion does not take over; empty when there is nothing.")] IReadOnlyList<string> Warnings);

/// <summary>The arguments of <c>reference.open</c>.</summary>
/// <param name="Path">The level project.</param>
public sealed record OpenReferenceArguments(
    [property: Description("The full path of the level project (.prj2) to load as the reference level.")] string Path);

/// <summary>The arguments of <c>reference.sounds</c>.</summary>
/// <param name="Name">A part of the name.</param>
/// <param name="Offset">How many matching sounds to skip.</param>
/// <param name="Limit">The most sounds to answer.</param>
public sealed record ReferenceSoundsArguments(
    [property: Description("Only sounds whose name contains this text, ignoring case, for example \"door\" or \"footstep\". Without it every name.")] string? Name = null,
    [property: Description("How many matching sounds to skip, from 0. For the next page, pass the offset of the previous answer plus the number of its sounds.")] int Offset = 0,
    [property: Description("The most sounds to answer, from 1 to 200; 50 by default.")] int Limit = AnswerPage.DefaultLimit);

/// <summary>A sound of the reference level.</summary>
/// <param name="Id">The id of the sound.</param>
/// <param name="Name">The name of the sound.</param>
/// <param name="InCatalog">Whether a sound catalog of the level holds the sound.</param>
/// <param name="Selected">Whether the level includes the sound.</param>
public sealed record ReferenceSound(
    [property: Description("The id of the sound: the soundId of a playSound command of an animation, and the shatterSoundId of a static.")] int Id,
    [property: Description("The name of the sound.")] string Name,
    [property: Description("Whether a loaded sound catalog of the level holds the sound; false for a sound that the level selects and no catalog holds, which the compiler leaves out.")] bool InCatalog,
    [property: Description("Whether the level selects the sound, so the compiler includes it.")] bool Selected);

/// <summary>What <c>reference.sounds</c> answers.</summary>
/// <param name="Level">The reference level.</param>
/// <param name="CatalogErrors">The sound catalogs that could not be loaded.</param>
/// <param name="Sounds">The sounds of the page.</param>
/// <param name="Total">The number of sounds that match.</param>
/// <param name="Offset">The offset of the page.</param>
/// <param name="Remaining">The number of matching sounds after the page.</param>
public sealed record ReferenceSoundList(
    [property: Description("The reference level; without one there are no sounds, and reference.open loads one.")] ReferenceLevelSummary Level,
    [property: Description("The sound catalogs of the level that could not be loaded, whose sounds are missing here.")] IReadOnlyList<string> CatalogErrors,
    [property: Description("The sounds of this page, by id: each sound of the loaded sound catalogs once, and the selected sounds that no catalog holds.")] IReadOnlyList<ReferenceSound> Sounds,
    [property: Description("The number of sounds that match the filter, on all pages.")] int Total,
    [property: Description("The position of the first sound of this page among the matches, from 0.")] int Offset,
    [property: Description("The number of matching sounds after this page; ask again with a larger offset to read them.")] int Remaining);
