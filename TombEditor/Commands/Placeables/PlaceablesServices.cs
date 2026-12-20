#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Composition;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Placeables;

namespace TombEditor.Commands.Placeables;

/// <summary>
/// The Queries of the Placeables group (<see cref="IPlaceablesServices"/>). The service holds no state: it reads the wads of the level of the accessor when a query runs.
/// </summary>
/// <param name="editor">Gives the editor whose level the queries read.</param>
public sealed class PlaceablesServices(EditorAccessor editor) : IPlaceablesServices
{
    /// <inheritdoc />
    public PlaceableListResult List(PlaceableListArguments arguments)
    {
        if (arguments.Offset < 0)
            throw new CommandInvalidArgumentsException($"The offset is {arguments.Offset}; it must be 0 or more.");

        if (arguments.Limit is < 1 or > PlaceableListArguments.MaxLimit)
            throw new CommandInvalidArgumentsException($"The limit is {arguments.Limit}; it must be from 1 to {PlaceableListArguments.MaxLimit}.");

        LevelSettings settings = editor.Current.Level.Settings;
        IReadOnlyList<Placeable> offered = PlaceableObjects.Of(settings);
        Placeable[] matches = [.. offered.Where(placeable => Matches(placeable, arguments))];

        PlaceableEntry[] page = [.. matches.Skip(arguments.Offset).Take(arguments.Limit).Select(static placeable => new PlaceableEntry(
            placeable.Kind,
            placeable.Id,
            placeable.Name,
            placeable.Category,
            placeable.CatalogCategory,
            placeable.TombEngineSlot,
            placeable.Wad,
            placeable.WadCount,
            placeable.Frames))];

        PlaceableCategoryCount[] categories = [.. offered.GroupBy(static placeable => placeable.Category).OrderBy(static group => group.Key)
            .Select(static group => new PlaceableCategoryCount(group.Key, group.Count()))];

        int remaining = Math.Max(0, matches.Length - arguments.Offset - page.Length);
        var result = new PlaceableListResult(settings.GameVersion, page, matches.Length, arguments.Offset, remaining, categories, string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    private static bool Matches(Placeable placeable, PlaceableListArguments arguments)
    {
        if (arguments.Kind is { } kind && placeable.Kind != kind)
            return false;

        if (arguments.Category is { } category && placeable.Category != category)
            return false;

        // The internal objects are left out unless they are asked for, by the flag or by their category.
        if (arguments.Category is null && !arguments.IncludeInternal && placeable.Category == PlaceableCategory.Internal)
            return false;

        if (string.IsNullOrEmpty(arguments.Name))
            return true;

        return placeable.Name.Contains(arguments.Name, StringComparison.OrdinalIgnoreCase)
            || (placeable.TombEngineSlot?.Contains(arguments.Name, StringComparison.OrdinalIgnoreCase) ?? false);
    }
}
