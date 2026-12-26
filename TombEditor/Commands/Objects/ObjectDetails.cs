#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text.Json.Serialization;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Analysis;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.Commands.Objects;

/// <summary>The rotation of an object, in degrees.</summary>
/// <param name="Y">The turn around the vertical axis.</param>
/// <param name="X">The tilt, for an object that tilts.</param>
/// <param name="Roll">The roll, for an object that rolls.</param>
public sealed record ObjectRotation(
    [property: Description("The turn around the vertical axis, in degrees from 0 to 360.")] float Y,
    [property: Description("The tilt up or down, in degrees from -90 to 90; null for an object that does not tilt.")] float? X,
    [property: Description("The roll around the view direction, in degrees from 0 to 360; null for an object that does not roll.")] float? Roll);

/// <summary>A size along the three axes, in world units.</summary>
/// <param name="X">The size along x.</param>
/// <param name="Y">The size upwards.</param>
/// <param name="Z">The size along z.</param>
public sealed record ObjectSize(
    [property: Description("The size along x, in world units (1024 units are a sector).")] float X,
    [property: Description("The size upwards, in world units (256 units are a click).")] float Y,
    [property: Description("The size along z, in world units.")] float Z);

/// <summary>A Lua property of a moveable or a static mesh (Tomb Engine).</summary>
/// <param name="Name">The internal name of the property.</param>
/// <param name="Value">The Lua value, as text.</param>
public sealed record LuaPropertyValue(
    [property: Description("The internal name of the property.")] string Name,
    [property: Description("The Lua value of the property, as Lua source text.")] string Value);

/// <summary>What a moveable or a static mesh holds beyond its position.</summary>
/// <param name="ItemId">The id of the object in the wads.</param>
/// <param name="ItemName">The name of the id in the catalog of the game version.</param>
/// <param name="Ocb">The OCB.</param>
/// <param name="Invisible">Whether a moveable is invisible.</param>
/// <param name="ClearBody">Whether a moveable is cleared when it dies.</param>
/// <param name="CodeBits">The five activation bits of a moveable.</param>
/// <param name="LuaProperties">The Lua properties.</param>
/// <param name="NgFlags">The flags of a static mesh in TRNG.</param>
public sealed record ItemDetails(
    [property: Description("The id of the moveable or static mesh in the wads of the level (the id that objects.add takes as itemId).")] uint ItemId,
    [property: Description("The name of that id in the catalog of the game version of the level.")] string ItemName,
    [property: Description("The OCB (object code bits): a number whose meaning depends on the object; in TRNG it holds the flags of a static mesh.")] short Ocb,
    [property: Description("Whether the moveable starts invisible; null for a static mesh.")] bool? Invisible,
    [property: Description("Whether the body of the moveable is cleared when it dies; null for a static mesh.")] bool? ClearBody,
    [property: Description("The five activation code bits of the moveable as a number from 0 to 31 (bit 0 is the first switch); null for a static mesh.")] int? CodeBits,
    [property: Description("The Lua properties that the object sets (Tomb Engine and TRX), by internal name; a property at its default is not listed. objects.get-lua-properties lists every property of the object with its type and default.")] IReadOnlyList<LuaPropertyValue> LuaProperties,
    [property: Description("The flags of a static mesh in TRNG by name, as the OCB holds them; null for a moveable and outside TRNG.")] NgStaticFlags? NgFlags)
{
    /// <summary>Compares every value, the Lua properties one by one, so the details equal the same details read again.</summary>
    /// <remarks>A member added to the record must be compared here too; <c>ObjectDetailsResultTests</c> fails until it is.</remarks>
    /// <param name="other">The other details.</param>
    /// <returns><see langword="true"/> when every value is equal.</returns>
    public bool Equals(ItemDetails? other)
    {
        return other is not null
            && ItemId == other.ItemId
            && ItemName == other.ItemName
            && Ocb == other.Ocb
            && Invisible == other.Invisible
            && ClearBody == other.ClearBody
            && CodeBits == other.CodeBits
            && LuaProperties.SequenceEqual(other.LuaProperties)
            && NgFlags == other.NgFlags;
    }

    /// <inheritdoc/>
    public override int GetHashCode()
        => HashCode.Combine(ItemId, Ocb, CodeBits, LuaProperties.Count, NgFlags);
}

/// <summary>The flags of a static mesh in TRNG, read from its OCB.</summary>
/// <param name="DisableCollision">Lara and the creatures pass through the mesh.</param>
/// <param name="GlassTransparency">The mesh is drawn as glass.</param>
/// <param name="IceTransparency">The mesh is drawn as ice.</param>
/// <param name="DamageLara">The mesh hurts Lara.</param>
/// <param name="BurnLara">The mesh sets Lara on fire.</param>
/// <param name="ExplodeKilling">The mesh explodes and kills Lara.</param>
/// <param name="PoisonLara">The mesh poisons Lara.</param>
/// <param name="HugeCollision">The mesh collides with its whole box.</param>
/// <param name="HardShatter">The mesh shatters only to strong weapons.</param>
/// <param name="HeavyTrigger">The mesh activates a heavy trigger on collision.</param>
/// <param name="SpecificShatter">The mesh is shattered by specific moveables.</param>
/// <param name="Scalable">Whether the OCB holds a scale.</param>
/// <param name="Scale">The scale of a scalable mesh.</param>
public sealed record NgStaticFlags(
    [property: Description("Disable collision. False while the mesh is scalable, as are the nine flags after it.")] bool DisableCollision,
    [property: Description("Glass transparency.")] bool GlassTransparency,
    [property: Description("Ice transparency.")] bool IceTransparency,
    [property: Description("Damage Lara on collision.")] bool DamageLara,
    [property: Description("Burn Lara on collision.")] bool BurnLara,
    [property: Description("Explode killing on collision.")] bool ExplodeKilling,
    [property: Description("Poison Lara on collision.")] bool PoisonLara,
    [property: Description("Huge collision.")] bool HugeCollision,
    [property: Description("Hard shatter.")] bool HardShatter,
    [property: Description("Activate heavy trigger on collision.")] bool HeavyTrigger,
    [property: Description("Shatterable by specific moveables.")] bool SpecificShatter,
    [property: Description("Whether the mesh is scalable: the OCB holds a scale instead of the first ten flags.")] bool Scalable,
    [property: Description("The scale of a scalable mesh in hundredths of the size of the model (100 is the size of the model); null when it is not scalable.")] int? Scale);

/// <summary>What a light holds.</summary>
/// <param name="Type">The type of the light.</param>
/// <param name="Color">The color.</param>
/// <param name="Intensity">The intensity.</param>
/// <param name="InnerRange">The inner range, in sectors.</param>
/// <param name="OuterRange">The outer range, in sectors.</param>
/// <param name="InnerAngle">The inner angle of a spot light, in degrees.</param>
/// <param name="OuterAngle">The outer angle of a spot light, in degrees.</param>
/// <param name="Enabled">Whether the light is on.</param>
/// <param name="Quality">The quality of the light.</param>
/// <param name="ObstructedByGeometry">Whether the room geometry casts shadows from the light.</param>
/// <param name="Dynamic">Whether the light lights moveables in the game.</param>
/// <param name="Static">Whether the light is baked into the room.</param>
/// <param name="ImportedGeometry">Whether the light lights imported geometry.</param>
/// <param name="CastsDynamicShadows">Whether the light casts dynamic shadows.</param>
public sealed record LightDetails(
    [property: Description("The type of the light: point, shadow, spot, effect, sun or fogBulb.")] LightType Type,
    [property: Description("The color, each component from 0 to 2 where 1 is normal brightness.")] ColorValue Color,
    [property: Description("The intensity; 1 is full, negative values darken.")] float Intensity,
    [property: Description("The range where the light is at full strength, in sectors (1024 world units each).")] float InnerRange,
    [property: Description("The range where the light fades out, in sectors.")] float OuterRange,
    [property: Description("The angle of full light of a spot light, in degrees.")] float InnerAngle,
    [property: Description("The angle where a spot light fades out, in degrees.")] float OuterAngle,
    [property: Description("Whether the light is on.")] bool Enabled,
    [property: Description("The quality of the baked lighting: default (the level setting), low, medium or high.")] LightQuality Quality,
    [property: Description("Whether the room geometry blocks the light when it is baked.")] bool ObstructedByGeometry,
    [property: Description("Whether the light lights moveables in the game.")] bool Dynamic,
    [property: Description("Whether the light is baked into the room geometry.")] bool Static,
    [property: Description("Whether the light lights imported geometry.")] bool ImportedGeometry,
    [property: Description("Whether the light casts dynamic shadows (point and spot lights in Tomb Engine).")] bool CastsDynamicShadows);

/// <summary>What a volume holds.</summary>
/// <param name="Shape">The shape.</param>
/// <param name="Size">The size of a box.</param>
/// <param name="Diameter">The diameter of a sphere.</param>
/// <param name="Enabled">Whether the volume is on.</param>
/// <param name="DetectInAdjacentRooms">Whether the volume detects objects in the rooms next to it.</param>
/// <param name="EventSet">The name of the event set.</param>
/// <param name="EventSetIndex">The index of the event set.</param>
public sealed record VolumeDetails(
    [property: Description("The shape of the volume: box or sphere.")] VolumeShape Shape,
    [property: Description("The size of a box volume along its own axes, in world units; null for a sphere.")] ObjectSize? Size,
    [property: Description("The diameter of a sphere volume, in world units; null for a box.")] float? Diameter,
    [property: Description("Whether the volume is on.")] bool Enabled,
    [property: Description("Whether the volume also detects objects in the rooms next to its room.")] bool DetectInAdjacentRooms,
    [property: Description("The name of the volume event set that the volume runs, or null when it has none.")] string? EventSet,
    [property: Description("The index of that event set in the volume event sets of eventSets.list, or null.")] int? EventSetIndex);

/// <summary>What a portal holds.</summary>
/// <param name="Direction">The direction of the portal.</param>
/// <param name="Destination">The slot of the room that the portal leads to.</param>
/// <param name="Opacity">The faces of the portal.</param>
/// <param name="Traversable">Whether Lara and the creatures can pass the portal.</param>
/// <param name="Mirror">Whether the portal is a classic mirror.</param>
/// <param name="Reflections">What the mirror of the portal reflects.</param>
public sealed record PortalDetails(
    [property: Description("Where the portal is: floor, ceiling, or a wall on a side (wallPositiveZ is north, wallNegativeZ south, wallPositiveX east, wallNegativeX west).")] PortalDirection Direction,
    [property: Description("The slot of the room that the portal leads to, or null when that room is not in the level.")] int? Destination,
    [property: Description("The faces of the portal: none (an open portal), solidFaces (drawn and not passable) or traversableFaces (drawn and passable, for water surfaces and the like).")] PortalOpacity Opacity,
    [property: Description("Whether Lara and the creatures can pass through the portal.")] bool Traversable,
    [property: Description("Whether the portal is a classic mirror.")] bool Mirror,
    [property: Description("What the mirror of the portal reflects (Tomb Engine); null in other versions. It counts only while the portal is a mirror.")] PortalReflections? Reflections);

/// <summary>What the mirror of a portal reflects.</summary>
/// <param name="Lara">Whether it reflects Lara.</param>
/// <param name="Moveables">Whether it reflects the moveables.</param>
/// <param name="Statics">Whether it reflects the static meshes.</param>
/// <param name="Sprites">Whether it reflects the sprites.</param>
/// <param name="Lights">Whether it reflects the lights.</param>
public sealed record PortalReflections(
    [property: Description("Whether the mirror reflects Lara.")] bool Lara,
    [property: Description("Whether the mirror reflects the moveables.")] bool Moveables,
    [property: Description("Whether the mirror reflects the static meshes.")] bool Statics,
    [property: Description("Whether the mirror reflects the sprites.")] bool Sprites,
    [property: Description("Whether the mirror reflects the lights.")] bool Lights);

/// <summary>The kinds of a parameter of a trigger.</summary>
public enum TriggerParameterKind
{
    /// <summary>A number.</summary>
    Number,

    /// <summary>A text.</summary>
    Text,

    /// <summary>An object of the level.</summary>
    Object,

    /// <summary>A room of the level.</summary>
    Room
}

/// <summary>A parameter of a trigger: its target, timer, extra or plugin.</summary>
/// <param name="Kind">What the parameter is.</param>
/// <param name="Name">The words that the editor shows for it.</param>
/// <param name="Number">The number.</param>
/// <param name="Text">The text.</param>
/// <param name="Object">The object.</param>
/// <param name="Fingerprint">The fingerprint of the object list of the room of the object.</param>
/// <param name="Room">The room.</param>
public sealed record TriggerParameter(
    [property: Description("What the parameter is: number, text, object or room.")] TriggerParameterKind Kind,
    [property: Description("The words that the editor shows for the parameter.")] string Name,
    [property: Description("The number, as triggers.edit takes it; null when the parameter is no number.")] int? Number,
    [property: Description("The text; null when the parameter is no text.")] string? Text,
    [property: Description("The object that the parameter names (its room and index); null when the parameter is no object or the object is in no room.")] ObjectSummary? Object,
    [property: Description("The fingerprint of the object list of the room of that object, to pass with its room and index; null without an object.")] string? Fingerprint,
    [property: Description("The slot of the room that the parameter names; null when the parameter is no room.")] int? Room);

/// <summary>What a trigger holds.</summary>
/// <param name="Type">The type of the trigger.</param>
/// <param name="TargetType">The kind of target.</param>
/// <param name="Target">The target.</param>
/// <param name="Timer">The timer.</param>
/// <param name="Extra">The extra parameter.</param>
/// <param name="Plugin">The plugin.</param>
/// <param name="OneShot">Whether the trigger works once.</param>
/// <param name="CodeBits">The five activation bits.</param>
public sealed record TriggerDetails(
    [property: Description("The type of the trigger: trigger, pad, switch, key, pickup, heavy, antipad, combat, dummy, antitrigger and so on.")] TriggerType Type,
    [property: Description("What the trigger acts on: object, camera, sink, flipMap, flipOn, flipOff, target, finishLevel, playAudio, flipEffect, secret, flyByCamera, volumeEvent, globalEvent and the TRNG kinds.")] TriggerTargetType TargetType,
    [property: Description("The target of the trigger, or null.")] TriggerParameter? Target,
    [property: Description("The timer of the trigger (seconds for most targets), or null.")] TriggerParameter? Timer,
    [property: Description("The extra parameter (TRNG and Tomb Engine), or null.")] TriggerParameter? Extra,
    [property: Description("The plugin of a TRNG trigger, or null.")] TriggerParameter? Plugin,
    [property: Description("Whether the trigger works only once.")] bool OneShot,
    [property: Description("The five activation code bits as a number from 0 to 31 (bit 0 is the first switch).")] int CodeBits);

/// <summary>What a camera holds.</summary>
/// <param name="Mode">The mode.</param>
/// <param name="MoveTimer">The move timer.</param>
/// <param name="GlideOut">Whether the camera glides out.</param>
public sealed record CameraDetails(
    [property: Description("The mode of the camera: default, locked or sniper.")] CameraInstanceMode Mode,
    [property: Description("The move timer of the camera, in the units of the game (0 to 31).")] int MoveTimer,
    [property: Description("Whether the camera glides back to Lara when it ends.")] bool GlideOut);

/// <summary>What a flyby camera holds.</summary>
/// <param name="Sequence">The sequence.</param>
/// <param name="Number">The number in the sequence.</param>
/// <param name="Timer">The timer.</param>
/// <param name="Flags">The flags.</param>
/// <param name="Speed">The speed.</param>
/// <param name="Fov">The field of view.</param>
public sealed record FlybyDetails(
    [property: Description("The number of the flyby sequence.")] int Sequence,
    [property: Description("The number of the camera in its sequence, from 0.")] int Number,
    [property: Description("The timer of the camera, in the units of the game (16 per frame).")] int Timer,
    [property: Description("The flags of the camera as a number; each of the 16 bits is a flag of the flyby editor.")] int Flags,
    [property: Description("The speed of the camera toward the next camera of its sequence, as the flyby editor shows it: from 0 to about 100 (the game stores 655 times this number); new cameras start at 1.")] float Speed,
    [property: Description("The field of view, in degrees.")] float Fov);

/// <summary>What a sound source holds.</summary>
/// <param name="SoundId">The sound.</param>
/// <param name="SoundName">The name of the sound.</param>
/// <param name="PlayMode">When the sound plays.</param>
public sealed record SoundSourceDetails(
    [property: Description("The id of the sound in the sound catalogs of the level, or -1 for none.")] int SoundId,
    [property: Description("The name of the sound, or Empty when the catalogs lack it.")] string SoundName,
    [property: Description("When the sound plays: always, onlyInBaseRoom, onlyInAlternateRoom or automatic.")] SoundSourcePlayMode PlayMode);

/// <summary>What a room sprite holds.</summary>
/// <param name="Sequence">The sprite sequence.</param>
/// <param name="Frame">The frame in the sequence.</param>
public sealed record SpriteDetails(
    [property: Description("The index of the sprite sequence in the wads of the level.")] int Sequence,
    [property: Description("The frame in the sequence, from 0.")] int Frame);

/// <summary>What a memo holds.</summary>
/// <param name="Text">The text.</param>
/// <param name="AlwaysDisplay">Whether the text is always shown.</param>
public sealed record MemoDetails(
    [property: Description("The text of the memo.")] string Text,
    [property: Description("Whether the editor always shows the text, not only when the memo is selected.")] bool AlwaysDisplay);

/// <summary>What an imported geometry holds.</summary>
/// <param name="Model">The name of the model.</param>
/// <param name="Path">The path of the model file.</param>
/// <param name="LightingModel">How the model is lit.</param>
/// <param name="SharpEdges">Whether the edges are sharp.</param>
/// <param name="Hidden">Whether the model is hidden.</param>
/// <param name="AlphaTest">Whether alpha test is used instead of alpha blending.</param>
public sealed record ImportedGeometryDetails(
    [property: Description("The name of the model, or null when the object has none.")] string? Model,
    [property: Description("The path of the model file as the level stores it, or null.")] string? Path,
    [property: Description("How the model is lit: noLighting, vertexColors, calculateFromLightsInRoom or tintAsAmbient.")] ImportedGeometryLightingModel LightingModel,
    [property: Description("Whether the edges of the model are sharp.")] bool SharpEdges,
    [property: Description("Whether the model is hidden in the game.")] bool Hidden,
    [property: Description("Whether the model uses alpha test instead of alpha blending.")] bool AlphaTest);

/// <summary>The offsets of the four corners of a surface of a ghost block, in units.</summary>
/// <param name="XnZn">The corner of the lower X and the lower Z.</param>
/// <param name="XpZn">The corner of the higher X and the lower Z.</param>
/// <param name="XpZp">The corner of the higher X and the higher Z.</param>
/// <param name="XnZp">The corner of the lower X and the higher Z.</param>
public sealed record CornerOffsets(
    [property: Description("The offset of the corner of the lower X and the lower Z, in units (256 per click).")] int XnZn,
    [property: Description("The offset of the corner of the higher X and the lower Z, in units.")] int XpZn,
    [property: Description("The offset of the corner of the higher X and the higher Z, in units.")] int XpZp,
    [property: Description("The offset of the corner of the lower X and the higher Z, in units.")] int XnZp);

/// <summary>What a ghost block holds.</summary>
/// <param name="Floor">The offsets of the floor.</param>
/// <param name="Ceiling">The offsets of the ceiling.</param>
/// <param name="CornersWithoutEffect">The corners that are hidden in a wall.</param>
/// <param name="FloorSplit">The diagonal of the floor, or <see langword="null"/> (then left out of the answer) when it has none.</param>
/// <param name="CeilingSplit">The diagonal of the ceiling, or <see langword="null"/> (then left out of the answer) when it has none.</param>
/// <param name="FloorStepHalf">The offsets of a step half of the floor that is not flat, or <see langword="null"/> (then left out of the answer).</param>
/// <param name="CeilingStepHalf">The offsets of a step half of the ceiling that is not flat, or <see langword="null"/> (then left out of the answer).</param>
/// <param name="WallHalf">Whether the main half of the diagonal is a wall; left out of the answer when it is not.</param>
public sealed record GhostBlockDetails(
    [property: Description("The offsets of the floor corners from the floor of the sector.")] CornerOffsets Floor,
    [property: Description("The offsets of the ceiling corners from the ceiling of the sector.")] CornerOffsets Ceiling,
    [property: Description("The corners whose offsets have no effect because they are hidden in a wall, separated by commas: the one in the solid half of a diagonal wall, all four of a full wall. The offsets are kept for when the wall is removed. Null when all four act.")] string? CornersWithoutEffect,
    [property: Description("The diagonal step that the ghost block gives the floor of the collision, by the corner of its main half (the solid half of a wall). The offset of the corner opposite is that of the step half; the other three are those of the main half. Left out when the ghost block has no diagonal in the floor.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    DiagonalSplit? FloorSplit = null,
    [property: Description("The same for the ceiling.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    DiagonalSplit? CeilingSplit = null,
    [property: Description("The offsets of the step half of the floor at the two ends of the diagonal, when it is not flat at its corner; left out otherwise.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    StepHalfHeights? FloorStepHalf = null,
    [property: Description("The same for the ceiling.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    StepHalfHeights? CeilingStepHalf = null,
    [property: Description("True when the main half of the diagonal is a wall that only the collision has; left out otherwise. A drawn wall in the sector stands in place of the diagonal and of this wall.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    bool WallHalf = false);

/// <summary>What <c>objects.get</c> answers: one object in full. Only the parts that the kind of the object has are set; the others are null.</summary>
/// <param name="Object">The summary of the object, with its address.</param>
/// <param name="Fingerprint">The fingerprint of the object list of the room.</param>
/// <param name="StateFingerprint">The fingerprint of the values of this answer.</param>
/// <param name="Rotation">The rotation.</param>
/// <param name="Color">The color.</param>
/// <param name="Scale">The scale.</param>
/// <param name="Size">The size.</param>
/// <param name="Item">The parts of a moveable or a static mesh.</param>
/// <param name="Light">The parts of a light.</param>
/// <param name="Volume">The parts of a volume.</param>
/// <param name="Portal">The parts of a portal.</param>
/// <param name="Trigger">The parts of a trigger.</param>
/// <param name="Camera">The parts of a camera.</param>
/// <param name="Flyby">The parts of a flyby camera.</param>
/// <param name="Sink">The strength of a sink.</param>
/// <param name="SoundSource">The parts of a sound source.</param>
/// <param name="Sprite">The parts of a room sprite.</param>
/// <param name="Memo">The parts of a memo.</param>
/// <param name="ImportedGeometry">The parts of an imported geometry.</param>
/// <param name="GhostBlock">The parts of a ghost block.</param>
/// <param name="TriggeredBy">The triggers that point at the object.</param>
public sealed record ObjectDetailsResult(
    [property: Description("The object: its room, its index, its kind, its position in world units relative to the room (or its sectors), its script id and its Lua name.")] ObjectSummary Object,
    [property: Description("The fingerprint of the object list of the room, to pass with the room and the index to the objects commands.")] string Fingerprint,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string StateFingerprint,
    [property: Description("The rotation in degrees, for an object that turns; otherwise null.")] ObjectRotation? Rotation,
    [property: Description("The color or tint, each component from 0 to 2 where 1 is normal; null for an object without a color.")] ColorValue? Color,
    [property: Description("The scale, where 1 is the normal size (a sphere volume: 1 per 128 units of diameter); null for an object that does not scale.")] float? Scale,
    [property: Description("The size, before the rotation, of a box volume, a moveable (in its first key frame), a static mesh or an imported geometry, with its scale; null for an object without a size.")] MeasuredSize? Size,
    [property: Description("The id, OCB, flags and Lua properties of a moveable or a static mesh; otherwise null.")] ItemDetails? Item,
    [property: Description("The settings of a light; otherwise null.")] LightDetails? Light,
    [property: Description("The shape, size and event set of a volume; otherwise null.")] VolumeDetails? Volume,
    [property: Description("The direction, destination and faces of a portal; otherwise null.")] PortalDetails? Portal,
    [property: Description("The type, target and parameters of a trigger; otherwise null.")] TriggerDetails? Trigger,
    [property: Description("The mode and timer of a camera; otherwise null.")] CameraDetails? Camera,
    [property: Description("The sequence, number, timer, speed and field of view of a flyby camera; otherwise null.")] FlybyDetails? Flyby,
    [property: Description("The strength of a sink as it is stored, from 0 (weak) up; the editor shows it plus one. Null for another kind.")] int? Sink,
    [property: Description("The sound and play mode of a sound source; otherwise null.")] SoundSourceDetails? SoundSource,
    [property: Description("The sprite sequence and frame of a room sprite; otherwise null.")] SpriteDetails? Sprite,
    [property: Description("The text of a memo; otherwise null.")] MemoDetails? Memo,
    [property: Description("The model and lighting of an imported geometry; otherwise null.")] ImportedGeometryDetails? ImportedGeometry,
    [property: Description("The corner offsets of a ghost block; otherwise null.")] GhostBlockDetails? GhostBlock,
    [property: Description("The triggers that point at the object, each as triggers.list shows it: its room, its index, the fingerprint of the object list of its room (the address the objects commands take) and its type, target and parameters; empty when none does.")] IReadOnlyList<TriggerEntry> TriggeredBy)
{
    /// <summary>Compares every value, the triggers one by one, so an answer equals the same object read again (the answer of an edit equals what <c>objects.get</c> reads then).</summary>
    /// <remarks>A member added to the record must be compared here too; <c>ObjectDetailsResultTests</c> fails until it is.</remarks>
    /// <param name="other">The other answer.</param>
    /// <returns><see langword="true"/> when every value is equal.</returns>
    public bool Equals(ObjectDetailsResult? other)
    {
        return other is not null
            && Object == other.Object
            && Fingerprint == other.Fingerprint
            && StateFingerprint == other.StateFingerprint
            && Rotation == other.Rotation
            && Color == other.Color
            && EqualityComparer<float?>.Default.Equals(Scale, other.Scale)
            && Size == other.Size
            && Item == other.Item
            && Light == other.Light
            && Volume == other.Volume
            && Portal == other.Portal
            && Trigger == other.Trigger
            && Camera == other.Camera
            && Flyby == other.Flyby
            && Sink == other.Sink
            && SoundSource == other.SoundSource
            && Sprite == other.Sprite
            && Memo == other.Memo
            && ImportedGeometry == other.ImportedGeometry
            && GhostBlock == other.GhostBlock
            && TriggeredBy.SequenceEqual(other.TriggeredBy);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
        => HashCode.Combine(Object, Fingerprint, StateFingerprint, TriggeredBy.Count);
}
