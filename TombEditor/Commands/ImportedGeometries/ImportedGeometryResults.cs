#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Serialization;
using TombEditor.Commands.Objects;
using TombLib.Graphics;

namespace TombEditor.Commands.ImportedGeometries;

/// <summary>An imported geometry model of the level.</summary>
/// <param name="Index">The index of the model.</param>
/// <param name="Name">The name.</param>
/// <param name="Path">The path of the file.</param>
/// <param name="Scale">The scale of the import.</param>
/// <param name="Loaded">Whether the model is loaded.</param>
/// <param name="Error">Why the model did not load.</param>
/// <param name="Triangles">The number of triangles.</param>
/// <param name="Objects">The number of objects that place the model.</param>
/// <param name="Size">The size of a loaded model, or <see langword="null"/>.</param>
public sealed record ImportedModelInfo(
    [property: Description("The index of the model in the list of the level, from 0.")] int Index,
    [property: Description("The name of the model.")] string Name,
    [property: Description("The path of the model file as the level stores it.")] string Path,
    [property: Description("The scale of the import: world units per unit of the file.")] float Scale,
    [property: Description("Whether the model is loaded; an object of a model that did not load is missing and is not compiled.")] bool Loaded,
    [property: Description("Why the model did not load, or null.")] string? Error,
    [property: Description("The number of triangles of a loaded model; 0 otherwise.")] int Triangles,
    [property: Description("The number of objects in the rooms that place the model.")] int Objects,
    [property: Description("The size of a loaded model at scale 1; left out otherwise.")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    MeasuredSize? Size = null);

/// <summary>What <c>importedGeometry.list</c> answers.</summary>
/// <param name="Models">The models of the page.</param>
/// <param name="Presets">The names of the import presets.</param>
/// <param name="Total">The number of models that the filter keeps.</param>
/// <param name="Offset">The offset of the page.</param>
/// <param name="Remaining">The number of models after the page.</param>
/// <param name="Fingerprint">The fingerprint of every model of the level.</param>
public sealed record ImportedGeometryListResult(
    [property: Description("The models of the page, in the order of their indexes.")] IReadOnlyList<ImportedModelInfo> Models,
    [property: Description("The names of the import presets that importedGeometry.load takes.")] IReadOnlyList<string> Presets,
    [property: Description("The number of models that the filter keeps; without a filter, the number of models of the level.")] int Total,
    [property: Description("The number of models skipped before the page.")] int Offset,
    [property: Description("The number of models after the page; pass offset plus the number of models of the page for the next one.")] int Remaining,
    [property: Description("The fingerprint of every model of the level, the same for each page and filter; it changes when a model is loaded or removed, or a value of a model changes. importedGeometry.remove takes it.")] string Fingerprint);

/// <summary>What <c>importedGeometry.load</c> answers.</summary>
/// <param name="Model">The new model.</param>
/// <param name="Fingerprint">The fingerprint of <c>importedGeometry.list</c> after the load.</param>
public sealed record LoadImportedGeometryResult(
    [property: Description("The model as importedGeometry.list shows it, with its index.")] ImportedModelInfo Model,
    [property: Description("The fingerprint of importedGeometry.list after the load.")] string Fingerprint);

/// <summary>What <c>importedGeometry.remove</c> answers.</summary>
/// <param name="Removed">The model that was removed.</param>
/// <param name="ObjectsWithoutModel">The number of objects that lost their model.</param>
/// <param name="List">The first page of the list after the removal.</param>
public sealed record RemoveImportedGeometryResult(
    [property: Description("The model that was removed, as importedGeometry.list showed it before.")] ImportedModelInfo Removed,
    [property: Description("The number of imported geometry objects in the rooms that placed the model. They stay in their rooms without a model and are not compiled; give them another model with importedGeometry.edit or delete them with objects.delete.")] int ObjectsWithoutModel,
    [property: Description("The first page of importedGeometry.list after the removal: the later models moved down one index, and its fingerprint is new.")] ImportedGeometryListResult List);

/// <summary>What <c>importedGeometry.add</c> and <c>importedGeometry.edit</c> answer.</summary>
/// <param name="Object">The object with its address.</param>
/// <param name="Fingerprint">The fingerprint of the object list of its room.</param>
/// <param name="Model">The index of the model.</param>
/// <param name="Scale">The scale.</param>
/// <param name="Color">The tint.</param>
/// <param name="Details">The model and the lighting.</param>
/// <param name="Changed">The names of what changed.</param>
public sealed record ImportedGeometryResult(
    [property: Description("The object as objects.list shows it: its room, index, position and Lua name.")] ObjectSummary Object,
    [property: Description("The fingerprint of the object list of its room, for the next command.")] string Fingerprint,
    [property: Description("The index of the model of the object in importedGeometry.list, or null when it has none.")] int? Model,
    [property: Description("The scale of the object.")] float Scale,
    [property: Description("The tint of the object.")] ColorValue Color,
    [property: Description("The model, the path and the lighting switches of the object.")] ImportedGeometryDetails Details,
    [property: Description("The names of what changed (model, scale, color, lightingModel, sharpEdges, hidden, alphaTest); empty when the object already had the values given, and then no undo step was made.")] IReadOnlyList<string> Changed);
