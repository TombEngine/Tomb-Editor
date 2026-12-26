#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.Objects;
using TombLib.LevelData;

namespace TombEditor.Commands.Lights;

/// <summary>
/// The settings of a light that a command changes; a setting that is left out keeps its value. A setting that the type of the light does not use is refused, so an agent learns which settings
/// matter for the type.
/// </summary>
/// <param name="Color">The color.</param>
/// <param name="Intensity">The intensity.</param>
/// <param name="InnerRange">The inner range, in sectors.</param>
/// <param name="OuterRange">The outer range, in sectors.</param>
/// <param name="InnerAngle">The inner angle of a spot light, in degrees.</param>
/// <param name="OuterAngle">The outer angle of a spot light, in degrees.</param>
/// <param name="DirectionY">The heading of a spot or sun light, in degrees.</param>
/// <param name="DirectionX">The tilt of a spot or sun light, in degrees.</param>
/// <param name="Enabled">Whether the light is on.</param>
/// <param name="Quality">The quality of the baked lighting.</param>
/// <param name="ObstructedByGeometry">Whether the room geometry blocks the light when it is baked.</param>
/// <param name="Static">Whether the light is baked into the rooms.</param>
/// <param name="Dynamic">Whether the light lights moveables in the game.</param>
/// <param name="ImportedGeometry">Whether the light lights imported geometry.</param>
/// <param name="CastsDynamicShadows">Whether the light casts dynamic shadows.</param>
public sealed record LightSettings(
    [property: Description("The color, each component from 0 to 2 where 1 is normal brightness. Every type uses it, except a fog bulb in TR4, which takes its density from the intensity.")] ColorValue? Color = null,
    [property: Description("The intensity, from -128 to 128; 1 is full strength, 0.5 the editor's default, and a negative value darkens (a shadow light starts at -0.5).")] float? Intensity = null,
    [property: Description("The distance of full strength, in sectors (1024 world units each), from 0 to 256. Point, shadow, effect and spot lights only.")] float? InnerRange = null,
    [property: Description("The distance where the light has faded out, in sectors, from 0 to 256. Every type but the sun.")] float? OuterRange = null,
    [property: Description("The angle of the cone of full light, in degrees from 0 to 180. Spot lights only.")] float? InnerAngle = null,
    [property: Description("The angle where the cone has faded out, in degrees from 0 to 180. Spot lights only.")] float? OuterAngle = null,
    [property: Description("The heading the light shines toward, in degrees: 0 toward +z, 90 toward +x, 180 toward -z, 270 toward -x. Spot and sun lights only.")] float? DirectionY = null,
    [property: Description("The tilt of the light, in degrees from -90 (straight down) through 0 (level) to 90 (straight up). Spot and sun lights only.")] float? DirectionX = null,
    [property: Description("Whether the light is on. A light that is off is neither baked nor given to the game.")] bool? Enabled = null,
    [property: Description("The quality of the baked lighting: default (the level setting), low, medium or high; higher qualities sample more points for soft shadows.")] LightQuality? Quality = null,
    [property: Description("Whether the room geometry between a face and the light blocks the light when it is baked. Point, shadow, spot and sun lights only.")] bool? ObstructedByGeometry = null,
    [property: Description("Whether the light is baked into the vertex colors of the room. Point, shadow, spot and sun lights only.")] bool? Static = null,
    [property: Description("Whether the game gets the light for its moveables. Point, shadow, spot and sun lights only; see the support of the answer for the game version.")] bool? Dynamic = null,
    [property: Description("Whether the light lights imported geometry. Point, shadow, spot and sun lights only.")] bool? ImportedGeometry = null,
    [property: Description("Whether the light casts dynamic shadows on moveables. Point and spot lights in Tomb Engine only.")] bool? CastsDynamicShadows = null);

/// <summary>The arguments of <c>lights.add</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The sector column.</param>
/// <param name="Z">The sector row.</param>
/// <param name="Type">The type of the light.</param>
/// <param name="Height">The height above the floor of the sector, in world units.</param>
/// <param name="Settings">The settings that differ from the defaults of the type.</param>
public sealed record AddLightArguments(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sector column in the room, from 0. The light sits at the middle of the sector, or of the open half of a sector with a diagonal wall.")] int X,
    [property: Description("The sector row in the room, from 0.")] int Z,
    [property: Description("The type of the light: point (a bulb that lights around it), shadow (a point light that darkens), spot (a cone with a direction), effect (a small point light that is only baked), sun (a direction that lights every face turned toward it, wherever it is) or fogBulb (volumetric fog, TR4 and later).")] LightType Type,
    [property: Description("The height of the light above the floor at that place, in world units (256 are a click, 1024 a sector); 0 puts it on the floor as the editor does.")] float Height = 0.0f,
    [property: Description("The settings that differ from the defaults of the type (white, intensity 0.5 or -0.5 for a shadow light, ranges 1 and 5 sectors, angles 20 and 25 degrees, pointing level toward +z).")] LightSettings? Settings = null);

/// <summary>The arguments of <c>lights.move</c>.</summary>
/// <param name="Target">The light.</param>
/// <param name="ToX">The new x coordinate.</param>
/// <param name="ToY">The new height.</param>
/// <param name="ToZ">The new z coordinate.</param>
public sealed record MoveLightArguments(
    [property: Description("The light: its room, index and fingerprint from lights.list or objects.list.")] ObjectTarget Target,
    [property: Description("The new x coordinate, in world units relative to the room (1024 units are a sector); it must lie in a sector of the room that is no wall, or in the open half of one with a diagonal wall. Left out, x stays.")] float? ToX = null,
    [property: Description("The new height, in world units relative to the y of the room (256 units are a click); up is positive. Left out, the height stays.")] float? ToY = null,
    [property: Description("The new z coordinate, in world units relative to the room; it must lie in a sector of the room that is no wall, or in the open half of one with a diagonal wall. Left out, z stays.")] float? ToZ = null);

/// <summary>The arguments of <c>lights.edit</c>.</summary>
/// <param name="Target">The light.</param>
/// <param name="Type">The new type.</param>
/// <param name="Settings">The settings to change.</param>
public sealed record EditLightArguments(
    [property: Description("The light: its room, index and fingerprint from lights.list or objects.list.")] ObjectTarget Target,
    [property: Description("The new type of the light; left out, the type stays. The settings are checked against the new type, and the values of the settings it does not use are kept.")] LightType? Type = null,
    [property: Description("The settings to change; the settings that are left out keep their values.")] LightSettings? Settings = null);

/// <summary>The arguments of <c>lights.set-room-ambient</c>.</summary>
/// <param name="Rooms">The slots of the rooms.</param>
/// <param name="Color">The ambient light.</param>
public sealed record SetRoomAmbientArguments(
    [property: Description("The slots of the rooms whose ambient light changes.")] IReadOnlyList<int> Rooms,
    [property: Description("The ambient light: the light that every face of the room gets before any light object, each component from 0 to 2 where 1 is normal brightness (the editor's default is 0.25). TR1 and TR2 store its brightness as a gray from 0 to 1.")] ColorValue Color);

/// <summary>The arguments of <c>lights.set-room-sun</c>.</summary>
/// <param name="Rooms">The slots of the rooms.</param>
/// <param name="Settings">The settings of the sun light.</param>
public sealed record SetRoomSunArguments(
    [property: Description("The slots of the rooms. A room with one sun light gets it changed; a room with none gets a new one in its middle; a room with more than one is refused (change them with lights.edit).")] IReadOnlyList<int> Rooms,
    [property: Description("The settings of the sun light; the settings that are left out keep their values, or the defaults of a new sun light (white, intensity 0.5, pointing level toward +z). A sun light uses the color, intensity, direction, on, quality, obstruction and usage settings, not the ranges or angles.")] LightSettings Settings);

/// <summary>The arguments of <c>lights.relight</c>.</summary>
/// <param name="Rooms">The slots of the rooms, or <see langword="null"/> for every room.</param>
public sealed record RelightArguments(
    [property: Description("The slots of the rooms to relight; without it every room of the level.")] IReadOnlyList<int>? Rooms = null);
