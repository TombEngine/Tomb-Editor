#nullable enable

using System.Collections.Generic;
using System.ComponentModel;
using TombEditor.Commands.Objects;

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
public sealed record ImportedModelInfo(
    [property: Description("The index of the model in the list of the level, from 0.")] int Index,
    [property: Description("The name of the model.")] string Name,
    [property: Description("The path of the model file as the level stores it.")] string Path,
    [property: Description("The scale of the import: world units per unit of the file.")] float Scale,
    [property: Description("Whether the model is loaded; an object of a model that did not load is missing and is not compiled.")] bool Loaded,
    [property: Description("Why the model did not load, or null.")] string? Error,
    [property: Description("The number of triangles of a loaded model; 0 otherwise.")] int Triangles,
    [property: Description("The number of objects in the rooms that place the model.")] int Objects);

/// <summary>What <c>importedGeometry.list</c> answers.</summary>
/// <param name="Models">The models of the page.</param>
/// <param name="Presets">The names of the import presets.</param>
/// <param name="Total">The number of models.</param>
/// <param name="Offset">The offset of the page.</param>
/// <param name="Remaining">The number of models after the page.</param>
/// <param name="Fingerprint">The fingerprint of the values of this answer.</param>
public sealed record ImportedGeometryListResult(
    [property: Description("The models of the page, in the order of their indexes.")] IReadOnlyList<ImportedModelInfo> Models,
    [property: Description("The names of the import presets that importedGeometry.load takes.")] IReadOnlyList<string> Presets,
    [property: Description("The number of models of the level.")] int Total,
    [property: Description("The number of models skipped before the page.")] int Offset,
    [property: Description("The number of models after the page; pass offset plus the number of models of the page for the next one.")] int Remaining,
    [property: Description("The fingerprint of the values of this answer; it changes when any of them changes.")] string Fingerprint);

/// <summary>What <c>importedGeometry.load</c> answers.</summary>
/// <param name="Model">The new model.</param>
/// <param name="Fingerprint">The fingerprint of <c>importedGeometry.list</c> after the load.</param>
public sealed record LoadImportedGeometryResult(
    [property: Description("The model as importedGeometry.list shows it, with its index.")] ImportedModelInfo Model,
    [property: Description("The fingerprint of the first page of importedGeometry.list after the load.")] string Fingerprint);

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
