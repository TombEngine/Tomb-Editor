#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Composition;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.Placeables;
using TombLib.Wad;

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
        LevelSettings settings = editor.Current.Level.Settings;
        int laraHeight = MovementProfile.Of(settings).Headroom;
        IReadOnlyList<Placeable> offered = PlaceableObjects.Of(settings);
        Placeable[] matches = [.. offered.Where(placeable => Matches(placeable, arguments))];

        (IReadOnlyList<Placeable> taken, int remaining) = AnswerPage.Take(matches, arguments.Offset, arguments.Limit);

        PlaceableEntry[] page = [.. taken.Select(placeable => new PlaceableEntry(
            placeable.Kind,
            placeable.Id,
            placeable.Name,
            placeable.Category,
            placeable.CatalogCategory,
            placeable.TombEngineSlot,
            placeable.Wad,
            placeable.WadCount,
            placeable.Frames,
            MeasuredSize.OfMeshes(ObjectOf(settings, placeable), laraHeight: laraHeight),
            placeable.Mesh,
            placeable.Kind == PlaceableKind.Moveable ? ObjectDescriber.PurposeOf(settings.GameVersion, placeable.Id) : null))];

        PlaceableCategoryCount[] categories = [.. offered.GroupBy(static placeable => placeable.Category).OrderBy(static group => group.Key)
            .Select(static group => new PlaceableCategoryCount(group.Key, group.Count()))];

        var result = new PlaceableListResult(settings.GameVersion, page, matches.Length, arguments.Offset, remaining, categories, string.Empty);

        return result with { Fingerprint = QueryFingerprint.Of(result) };
    }

    /// <inheritdoc />
    public PlaceableDescribeResult Describe(PlaceableDescribeArguments arguments)
        => ObjectDescriber.Describe(editor.Current.Level.Settings, arguments);

    private static IWadObject? ObjectOf(LevelSettings settings, Placeable placeable)
        => placeable.Kind switch
        {
            PlaceableKind.Moveable => settings.WadTryGetMoveable(new WadMoveableId(placeable.Id)),
            PlaceableKind.Static => settings.WadTryGetStatic(new WadStaticId(placeable.Id)),
            _ => null
        };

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
            || (placeable.TombEngineSlot?.Contains(arguments.Name, StringComparison.OrdinalIgnoreCase) ?? false)
            || (placeable.Mesh?.Contains(arguments.Name, StringComparison.OrdinalIgnoreCase) ?? false);
    }
}
