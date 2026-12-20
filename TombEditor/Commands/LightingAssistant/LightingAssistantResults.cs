#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.Lights;
using TombEditor.Commands.Objects;
using TombLib.LevelData.Analysis.Lighting;
using TombLib.LevelData.Analysis.TextViews;

namespace TombEditor.Commands.LightingAssistant;

/// <summary>The limits that the lighting assistant judges rooms by, in percent of normal brightness.</summary>
/// <param name="TooDark">The mean floor brightness below which a room is too dark.</param>
/// <param name="Flat">The mean depth below which a room is flat.</param>
/// <param name="SuggestedDepth">The depth that a suggested sun light aims at.</param>
public sealed record LightingLimits(
    [property: Description("A room is too dark when the mean brightness of its floors is below this, in percent of normal brightness: below the ambient light of a new room (25), so the floor reads as black in the game.")] float TooDark,
    [property: Description("A room is flat when its depth is below this, in percent of normal brightness: two steps of the 5-bit room vertex colors of TR3 to TR5, a difference that barely shows.")] float Flat,
    [property: Description("The depth that a suggested sun light aims at, in percent of normal brightness: enough to show the shape of the room while the light stays subtle.")] float SuggestedDepth);

/// <summary>A sun light that would give a flat room depth, with the command and settings that place it.</summary>
/// <param name="Command">The command that applies the settings.</param>
/// <param name="Target">The sun light to change with <c>lights.edit</c>, or <see langword="null"/> for <c>lights.set-room-sun</c>.</param>
/// <param name="Settings">The settings.</param>
/// <param name="ExpectedDepth">The depth that the room would have with the light.</param>
/// <param name="Support">What a sun light does in the game version of the level.</param>
public sealed record SunSuggestionEntry(
    [property: Description("The command that applies the settings: lights.set-room-sun with the room and these settings (it changes the one sun light of the room, or adds one in its middle), or lights.edit with target and these settings when the room has more than one sun light.")] string Command,
    [property: Description("The sun light to change with lights.edit: its room, index and the fingerprint of the object list of the room; null when lights.set-room-sun is the command.")] ObjectTarget? Target,
    [property: Description("The settings of the sun light, as lights.set-room-sun and lights.edit take them: color, intensity, direction in degrees, on, baked (static) and obstruction. A room that has a sun keeps its color and direction, and its intensity when that is stronger already.")] LightSettings Settings,
    [property: Description("The depth that the room would have with this sun light and its other lights, in percent of normal brightness, measured as the check measures it.")] int ExpectedDepth,
    [property: Description("What a sun light does in the game version of the level: it is always baked into the rooms, and it lights moveables from TR3 on.")] LightGameSupport Support);

/// <summary>What the lighting assistant finds in one room.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Name">The name of the room.</param>
/// <param name="Problems">The problems found.</param>
/// <param name="MeantToBeDark">Whether the room is meant to be dark.</param>
/// <param name="FloorSectors">The number of sectors with a floor.</param>
/// <param name="MeanBrightness">The mean brightness of the floors.</param>
/// <param name="MinBrightness">The brightness of the darkest floor.</param>
/// <param name="MaxBrightness">The brightness of the brightest floor.</param>
/// <param name="DarkSectors">The number of floors below the too dark limit.</param>
/// <param name="MeanColor">The mean baked color of the floors.</param>
/// <param name="Depth">The mean depth of the room.</param>
/// <param name="Lights">The number of baked lights that are on.</param>
/// <param name="DirectionalLights">The number of those that give depth.</param>
/// <param name="Suns">The number of sun lights of the room.</param>
/// <param name="Advice">What to do, in plain words.</param>
/// <param name="Suggestion">The sun light for a flat room, or <see langword="null"/>.</param>
public sealed record RoomLightingEntry(
    [property: Description("The slot of the room in the level.")] int Room,
    [property: Description("The name of the room.")] string Name,
    [property: Description("The problems found: tooDark (the mean brightness of the floors is below the limit) and flat (faces get about the same light whatever way they face); empty when none.")] IReadOnlyList<LightingProblem> Problems,
    [property: Description("Whether the room is meant to be dark (named in darkRooms or meantToBeDark, or tagged dark): such a room has no problems and gets no sun light.")] bool MeantToBeDark,
    [property: Description("The number of sectors that draw a floor face, which the brightness is measured on.")] int FloorSectors,
    [property: Description("The mean brightness of the floors, in percent of normal brightness (100 shows a texture as painted, 200 is the most the engines show); null when no sector draws a floor.")] int? MeanBrightness,
    [property: Description("The brightness of the darkest floor, in percent; null when no sector draws a floor.")] int? MinBrightness,
    [property: Description("The brightness of the brightest floor, in percent; null when no sector draws a floor.")] int? MaxBrightness,
    [property: Description("The number of floors darker than the too dark limit.")] int DarkSectors,
    [property: Description("The mean baked color of the floors, each component from 0 to 2 where 1 is normal brightness: the tone of the light of the room.")] ColorValue MeanColor,
    [property: Description("The depth of the room, in percent of normal brightness: how much brighter the brightest of the faces that face the six axis directions is than the darkest one, at the middle of each sector, on average. Only sun and spot lights give depth; the baking lights faces with point, shadow and effect lights by distance alone.")] int Depth,
    [property: Description("The number of lights of the room that are on and baked into it (their static setting is on).")] int Lights,
    [property: Description("The number of those that give depth: sun and spot lights.")] int DirectionalLights,
    [property: Description("The number of sun lights of the room, whatever their settings.")] int Suns,
    [property: Description("What to do about the problems, in plain words, with the commands; empty when there is no problem.")] string Advice,
    [property: Description("A subtle sun light that gives the flat room depth, with the command that places it; null when the room is not flat. It is a suggestion: nothing was changed.")] SunSuggestionEntry? Suggestion);

/// <summary>What <c>lights.levels</c> answers: the summary of the room and the grids of its light.</summary>
/// <param name="Summary">What the assistant finds in the room.</param>
/// <param name="Area">The sectors drawn.</param>
/// <param name="Cut">Why less than the asked area was drawn, or <see langword="null"/>.</param>
/// <param name="Reading">How to read the grids.</param>
/// <param name="Light">The grid of the brightness of the floors.</param>
/// <param name="Depth">The grid of the depth of the sectors.</param>
/// <param name="Limits">The limits of the checks.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record RoomLightLevelsResult(
    [property: Description("What the lighting assistant finds in the whole room, as lights.check answers it.")] RoomLightingEntry Summary,
    [property: Description("The sectors that the grids show, in the coordinates of the room.")] SectorRect Area,
    [property: Description("Why the grids show less than the asked area, with the way to see the rest; null when they show all of it.")] string? Cut,
    [property: Description("How to read the grids: the orientation, the labels and the units.")] string Reading,
    [property: Description("The grid named light: the mean brightness of the floor of each sector in percent, - where a sector draws no floor (an opening in the floor or a wall portal), # for a wall.")] TextLayer Light,
    [property: Description("The grid named depth: the depth at the middle of each sector in percent, # for a wall.")] TextLayer Depth,
    [property: Description("The limits that the checks use, in percent of normal brightness.")] LightingLimits Limits,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>What <c>lights.check</c> answers: the counts over the checked rooms and one page of the rooms.</summary>
/// <param name="Checked">The number of rooms checked.</param>
/// <param name="TooDark">The number of rooms that are too dark.</param>
/// <param name="Flat">The number of rooms that are flat.</param>
/// <param name="MeantToBeDark">The number of rooms meant to be dark.</param>
/// <param name="Rooms">The rooms of the page.</param>
/// <param name="Total">The number of rooms that the check answers, on all pages.</param>
/// <param name="Offset">The offset of the first room of the page.</param>
/// <param name="Remaining">The number of rooms after the page.</param>
/// <param name="Limits">The limits of the checks.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record LightingCheckResult(
    [property: Description("The number of rooms checked.")] int Checked,
    [property: Description("The number of checked rooms that are too dark.")] int TooDark,
    [property: Description("The number of checked rooms that are flat.")] int Flat,
    [property: Description("The number of checked rooms that are meant to be dark.")] int MeantToBeDark,
    [property: Description("The rooms of this page, by slot: the rooms with a problem, or every checked room when all is true.")] IReadOnlyList<RoomLightingEntry> Rooms,
    [property: Description("The number of rooms that the check answers, on all pages.")] int Total,
    [property: Description("The position of the first room of this page among them, from 0.")] int Offset,
    [property: Description("The number of rooms after this page; ask again with a larger offset to read them.")] int Remaining,
    [property: Description("The limits that the checks use, in percent of normal brightness.")] LightingLimits Limits,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);
