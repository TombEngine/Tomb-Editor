#nullable enable

using System.ComponentModel;
using TombEditor.Commands.Objects;
using TombLib.LevelData;

namespace TombEditor.Commands.ImportedGeometries;

/// <summary>The arguments of <c>importedGeometry.list</c>.</summary>
/// <param name="Filter">The text that the name or the path of a listed model holds.</param>
/// <param name="Offset">How many models to skip.</param>
/// <param name="Limit">The most models to list.</param>
public sealed record ImportedGeometryListArguments(
    [property: Description("Lists only the models whose name or path holds this text, ignoring case; left out, every model.")] string? Filter = null,
    [property: Description("How many models to skip, from 0, for the next page.")] int Offset = 0,
    [property: Description("The most models to list, from 1 to 200; 50 by default.")] int Limit = AnswerPage.DefaultLimit);

/// <summary>The arguments of <c>importedGeometry.load</c>.</summary>
/// <param name="Path">The model file.</param>
/// <param name="Preset">The import preset.</param>
/// <param name="Scale">The scale of the import.</param>
/// <param name="Name">The name of the model.</param>
public sealed record LoadImportedGeometryArguments(
    [property: Description("The full path of the model file (obj, fbx, dae, 3ds, mqo, ply and the other formats of the import window), or a path relative to the folder of a saved level.")] string Path,
    [property: Description("The import preset by name, as importedGeometry.list lists them; left out, the first one ('Normal scale to TR scale').")] string? Preset = null,
    [property: Description("The scale of the import: world units per unit of the file, 420 for a model of a real thing in metres. Left out, that of the preset, which is 1024 (a sector) for most of them.")] float? Scale = null,
    [property: Description("The name of the model in the level; left out, the file name without its extension.")] string? Name = null);

/// <summary>A model of the level, by its index or its name.</summary>
/// <param name="Index">The index of the model.</param>
/// <param name="Name">The name of the model.</param>
public sealed record ImportedModelReference(
    [property: Description("The index of the model, as importedGeometry.list gives it.")] int? Index = null,
    [property: Description("The name of the model, instead of the index; it must name one model.")] string? Name = null);

/// <summary>The arguments of <c>importedGeometry.add</c>.</summary>
/// <param name="Room">The slot of the room.</param>
/// <param name="X">The sector column.</param>
/// <param name="Z">The sector row.</param>
/// <param name="Model">The model.</param>
/// <param name="Height">The height above the floor.</param>
/// <param name="Scale">The scale.</param>
/// <param name="RotationY">The turn.</param>
public sealed record AddImportedGeometryArguments(
    [property: Description("The slot of the room.")] int Room,
    [property: Description("The sector column in the room, from 0; the object is placed at the middle of the sector.")] int X,
    [property: Description("The sector row in the room, from 0.")] int Z,
    [property: Description("The model, by index or name from importedGeometry.list.")] ImportedModelReference Model,
    [property: Description("The height of the origin of the model above the floor at the middle of the sector, in world units; 0 by default.")] float Height = 0.0f,
    [property: Description("The scale of the object, greater than 0; 1 by default (the size of the import).")] float Scale = 1.0f,
    [property: Description("The turn around the vertical axis, in degrees; 0 by default.")] float RotationY = 0.0f);

/// <summary>The arguments of <c>importedGeometry.edit</c>.</summary>
/// <param name="Geometry">The object.</param>
/// <param name="Model">The new model.</param>
/// <param name="Scale">The new scale.</param>
/// <param name="Color">The new tint.</param>
/// <param name="LightingModel">The new lighting.</param>
/// <param name="SharpEdges">Whether the edges are sharp.</param>
/// <param name="Hidden">Whether the object is hidden in the game.</param>
/// <param name="AlphaTest">Whether alpha test is used.</param>
public sealed record EditImportedGeometryArguments(
    [property: Description("The imported geometry object: its room, index and fingerprint from objects.list, or its Lua name.")] ObjectTarget Geometry,
    [property: Description("The new model, by index or name from importedGeometry.list; left out, it stays.")] ImportedModelReference? Model = null,
    [property: Description("The new scale, greater than 0; left out, it stays.")] float? Scale = null,
    [property: Description("The new tint, each component from 0 to 2 where 1 leaves the model as it is; left out, it stays.")] ColorValue? Color = null,
    [property: Description("How the model is lit: noLighting, vertexColors, calculateFromLightsInRoom or tintAsAmbient; left out, it stays.")] ImportedGeometryLightingModel? LightingModel = null,
    [property: Description("Whether the edges of the model are sharp (no smoothing of the normals); left out, it stays.")] bool? SharpEdges = null,
    [property: Description("Whether the object is hidden in the game; left out, it stays.")] bool? Hidden = null,
    [property: Description("Whether the model uses alpha test instead of alpha blending; left out, it stays.")] bool? AlphaTest = null);

/// <summary>The arguments of <c>importedGeometry.remove</c>.</summary>
/// <param name="Index">The index of the model.</param>
/// <param name="Fingerprint">The fingerprint of the list that the index comes from.</param>
public sealed record RemoveImportedGeometryArguments(
    [property: Description("The index of the model, as importedGeometry.list gives it.")] int Index,
    [property: Description("The fingerprint of the answer of importedGeometry.list that the index comes from; the command refuses when the models changed since.")] string Fingerprint);
