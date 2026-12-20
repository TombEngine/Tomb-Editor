#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands.Objects;
using TombEditor.Composition;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Analysis.TextViews;

namespace TombEditor.Commands.TextViews;

/// <summary>
/// The Queries that draw a room as text (<see cref="ITextViewServices"/>): thin commands over <see cref="RoomTextMap"/> and <see cref="RoomTextSection"/>, which check the
/// arguments and add the addresses of the objects. The service holds no state: it reads the editor of the accessor when a query runs.
/// </summary>
/// <param name="editor">Gives the editor whose level the queries read.</param>
public sealed class TextViewServices(EditorAccessor editor) : ITextViewServices
{
    /// <summary>The most objects that a map lists.</summary>
    public const int MaxListedObjects = 100;

    private Level Level
        => editor.Current.Level;

    /// <inheritdoc />
    public RoomMapResult Map(RoomMapArguments arguments)
    {
        Level level = Level;
        Room room = RoomLookup.Get(level, arguments.Room);
        RectangleInt2? window = arguments.Area?.ToArea(arguments.Room, room);

        if (arguments.Layers is { Count: 0 })
            throw new CommandInvalidArgumentsException("The list of layers is empty. Name at least one of plan, floor, ceiling, objects and flags, or leave layers out for all of them.");

        if (arguments.ObjectKinds is { Count: 0 })
            throw new CommandInvalidArgumentsException("The list of object kinds is empty. Name at least one kind, or leave objectKinds out for every kind.");

        RoomMapView view = RoomTextMap.Render(room, window, arguments.Layers, arguments.ObjectKinds);
        var book = new ObjectAddressBook(level);
        IReadOnlyList<ObjectInstance> objects = book.ObjectsOf(room);

        MapObjectEntry[] listed = [.. view.Objects.Take(MaxListedObjects).Select(mark => new MapObjectEntry(
            mark.Symbol.ToString(),
            IndexOf(objects, mark.Instance),
            ObjectList.KindOf(mark.Instance),
            mark.Instance.ToString() ?? string.Empty,
            mark.X,
            mark.Z))];

        RoomMapResult map = new(
            arguments.Room,
            room.Name,
            room.NumXSectors,
            room.NumZSectors,
            room.Position.Y,
            room.Properties.Type,
            SectorRect.From(view.Area),
            view.Cut,
            RoomTextMap.Reading,
            view.Layers,
            view.Portals,
            listed,
            view.Objects.Count - listed.Length,
            book.FingerprintOf(room),
            string.Empty);

        return map with { Fingerprint = QueryFingerprint.Of(map) };
    }

    /// <inheritdoc />
    public RoomSectionResult Section(RoomSectionArguments arguments)
    {
        Room room = RoomLookup.Get(Level, arguments.Room);
        bool alongX = arguments.Axis == SectionAxis.X;
        int across = alongX ? room.NumZSectors : room.NumXSectors;
        int along = alongX ? room.NumXSectors : room.NumZSectors;
        string acrossName = alongX ? "z" : "x";
        string alongName = alongX ? "x" : "z";

        if (arguments.At < 0 || arguments.At >= across)
        {
            throw new CommandInvalidArgumentsException(
                $"A cut along {alongName} runs through one {acrossName}, and room {arguments.Room} has {acrossName} 0 to {across - 1}; at is {arguments.At}.");
        }

        int from = arguments.From ?? 0;
        int to = arguments.To ?? along - 1;

        if (from < 0 || to >= along || from > to)
        {
            throw new CommandInvalidArgumentsException(
                $"The range {from} to {to} is not a part of the {alongName} of room {arguments.Room}, which runs from 0 to {along - 1}; from must not be above to.");
        }

        RoomSectionView view = RoomTextSection.Render(room, arguments.Axis, arguments.At, from, to);

        RoomSectionResult section = new(
            arguments.Room,
            arguments.Axis,
            arguments.At,
            view.From,
            view.To,
            view.Cut,
            view.Reading,
            view.Bottom,
            view.Top,
            view.ClicksPerRow,
            view.Section,
            view.Portals,
            string.Empty);

        return section with { Fingerprint = QueryFingerprint.Of(section) };
    }

    private static int IndexOf(IReadOnlyList<ObjectInstance> objects, ObjectInstance instance)
    {
        for (int index = 0; index < objects.Count; index++)
        {
            if (ReferenceEquals(objects[index], instance))
                return index;
        }

        throw new InvalidOperationException($"The object {instance} is not in the object list of its room.");
    }
}
