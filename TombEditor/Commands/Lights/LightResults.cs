#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.Objects;
using TombLib.LevelData;
using TombLib.LevelData.Lighting;

namespace TombEditor.Commands.Lights;

/// <summary>What a light of a type does in the game version of the level.</summary>
/// <param name="BakedIntoRooms">Whether the light is baked into the rooms.</param>
/// <param name="LightsMoveables">Whether the game gets the light for its moveables.</param>
/// <param name="Notes">What the game version ignores or changes.</param>
public sealed record LightGameSupport(
    [property: Description("Whether the light is baked into the vertex colors of the rooms when its static setting is on (every type but the fog bulb, in every game version).")] bool BakedIntoRooms,
    [property: Description("Whether the game gets the light for its moveables when its dynamic setting is on: point lights in every version, sun lights from TR3, spot, shadow and fog bulb lights from TR4, never an effect light.")] bool LightsMoveables,
    [property: Description("What the game version ignores or changes for this light, in plain words; empty when nothing.")] IReadOnlyList<string> Notes)
{
    /// <summary>Describes what a light of a type does in a level.</summary>
    /// <param name="type">The type of the light.</param>
    /// <param name="settings">The settings of the level.</param>
    /// <returns>The description.</returns>
    internal static LightGameSupport Of(LightType type, LevelSettings settings)
        => new(LightTypeTraits.IsBaked(type), settings.Engine.Lights.LightsMoveables(type), LightNotes.For(type, settings.GameVersion));
}

/// <summary>What <c>lights.add</c>, <c>lights.move</c> and <c>lights.edit</c> answer: the light after the change.</summary>
/// <param name="Light">The light with its address and settings.</param>
/// <param name="Changed">The names of the settings that changed.</param>
/// <param name="Support">What the light does in the game version of the level.</param>
/// <param name="LightingPending">Whether the editor shows the new lighting only after a relight.</param>
public sealed record LightResult(
    [property: Description("The light after the change, as lights.list gives it: its address (room, index and the fingerprint of the object list of the room, for the next command), position in world units relative to the room, direction in degrees and settings.")] LightEntry Light,
    [property: Description("The names of what changed, as the arguments name them (type, position, color, intensity, innerRange and so on); empty when the light already had the values given, and then no undo step was made.")] IReadOnlyList<string> Changed,
    [property: Description("What a light of this type does in the game version of the level.")] LightGameSupport Support,
    [property: Description("Whether the viewport of the editor still shows the old lighting of the room: the editor bakes lights at once only in its Lighting mode. lights.relight shows the new lighting; the compiled level always has it.")] bool LightingPending);

/// <summary>The ambient light of one room after <c>lights.set-room-ambient</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Color">The ambient light that the room has now.</param>
/// <param name="Changed">Whether it changed.</param>
public sealed record RoomAmbientEntry(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The ambient light that the room has now, each component from 0 to 2 where 1 is normal brightness.")] ColorValue Color,
    [property: Description("Whether the ambient light changed; false when the room already had it.")] bool Changed);

/// <summary>What <c>lights.set-room-ambient</c> answers.</summary>
/// <param name="Rooms">The rooms with their ambient light.</param>
/// <param name="ConvertedToGray">Whether the color was stored as a gray.</param>
/// <param name="LightingPending">Whether the editor shows the new lighting only after a relight.</param>
public sealed record RoomAmbientResult(
    [property: Description("The rooms, in the order given, with the ambient light that each one has now.")] IReadOnlyList<RoomAmbientEntry> Rooms,
    [property: Description("Whether the color was stored as its brightness in gray, from 0 to 1, because TR1 and TR2 light rooms in gray.")] bool ConvertedToGray,
    [property: Description("Whether the viewport of the editor still shows the old lighting of the rooms: lights.relight shows the new lighting; the compiled level always has it.")] bool LightingPending);

/// <summary>The sun light of one room after <c>lights.set-room-sun</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="Added">Whether the sun light is new.</param>
/// <param name="Sun">The sun light.</param>
/// <param name="Changed">The names of the settings that changed.</param>
public sealed record RoomSunEntry(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("Whether the room had no sun light and got a new one in its middle.")] bool Added,
    [property: Description("The sun light, as lights.list gives it, with its address for lights.edit, lights.move and objects.delete.")] LightEntry Sun,
    [property: Description("The names of the settings that changed on a sun light that the room had; empty for a new one and when it already had the values given.")] IReadOnlyList<string> Changed);

/// <summary>What <c>lights.set-room-sun</c> answers.</summary>
/// <param name="Rooms">The rooms with their sun light.</param>
/// <param name="Support">What a sun light does in the game version of the level.</param>
/// <param name="LightingPending">Whether the editor shows the new lighting only after a relight.</param>
public sealed record RoomSunResult(
    [property: Description("The rooms, in the order given, with the sun light that each one has now.")] IReadOnlyList<RoomSunEntry> Rooms,
    [property: Description("What a sun light does in the game version of the level.")] LightGameSupport Support,
    [property: Description("Whether the viewport of the editor still shows the old lighting of the rooms: lights.relight shows the new lighting; the compiled level always has it.")] bool LightingPending);

/// <summary>What <c>lights.relight</c> answers.</summary>
/// <param name="Rooms">The slots of the rooms that were relit.</param>
/// <param name="HighQuality">Whether the lighting was computed in high quality.</param>
public sealed record RelightResult(
    [property: Description("The slots of the rooms whose lighting was computed, in the order of the slots.")] IReadOnlyList<int> Rooms,
    [property: Description("Whether the lighting was computed in high quality (the soft shadows of the quality of each light), as the editor's high quality light preview setting says; otherwise one sample a light. The level compiler bakes the lighting again on its own.")] bool HighQuality);
