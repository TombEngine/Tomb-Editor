#nullable enable

using Nickelony.Toolkit.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Commands.Objects;

/// <summary>
/// Lists, finds, describes and reads the objects of a level: what <c>objects.list</c> and <c>objects.get</c> answer, and how the commands find the object that an address names.
/// An object is named by the slot of its room, its index in the object list of the room and the fingerprint of that list, or by its script id or its Lua name.
/// </summary>
/// <param name="session">The session of the level.</param>
public sealed class ObjectLookup(LevelSession session)
{
    /// <summary>Lists the objects of a room, or a page of those of the whole level.</summary>
    /// <param name="arguments">The room, the Lua name and the page.</param>
    /// <returns>The objects with their indexes and the fingerprints of the lists that they are in.</returns>
    public ObjectListResult List(ListObjectsArguments arguments)
    {
        AnswerPage.Check(arguments.Offset, arguments.Limit);

        var book = new ObjectAddressBook(session.Level);
        ObjectAddressBook.Entry[] matches = [.. book.ListOf<ObjectInstance>(arguments.Room)
            .Where(entry => arguments.LuaName is not { } name || entry.Summary.LuaName?.Contains(name, StringComparison.OrdinalIgnoreCase) == true)];

        if (arguments.Room is { } room)
            return new ObjectListResult(room, book.FingerprintOf(ResolveRoom(room)), [.. matches.Select(static entry => entry.Summary)]);

        (IReadOnlyList<ObjectAddressBook.Entry> page, int remaining) = AnswerPage.Take(matches, arguments.Offset, arguments.Limit);

        return new ObjectListResult(null, null, [.. page.Select(static entry => entry.Summary)],
            [.. page.DistinctBy(static entry => entry.Summary.Room).Select(static entry => new RoomFingerprint(entry.Summary.Room, entry.Fingerprint))], remaining);
    }

    /// <summary>Finds the room of a slot.</summary>
    /// <param name="slot">The slot in the room list of the level.</param>
    /// <returns>The room.</returns>
    public Room ResolveRoom(int slot)
        => RoomLookup.Get(session.Level, slot);

    /// <summary>Finds the object that an address names, and refuses an address that the room list outdated.</summary>
    /// <param name="target">The address.</param>
    /// <returns>The object.</returns>
    public ObjectInstance Resolve(ObjectTarget target)
    {
        if (target.ScriptId is not null && target.LuaName is not null)
            throw new CommandInvalidArgumentsException("Give the script id or the Lua name of the object, not both.");

        if (target.ScriptId is { } scriptId)
        {
            return FindOne(
                session.Level.GetAllObjects().Where(instance => instance is IHasScriptID scripted && scripted.ScriptId == scriptId),
                $"No object has the script id {scriptId}.",
                $"the script id {scriptId}");
        }

        if (target.LuaName is { } luaName)
        {
            if (string.IsNullOrEmpty(luaName))
                throw new CommandInvalidArgumentsException("The Lua name must not be empty.");

            return FindOne(
                session.Level.GetAllObjects().Where(instance => instance is IHasLuaName named && named.LuaName == luaName),
                $"No object has the Lua name '{luaName}'.",
                $"the Lua name {luaName}");
        }

        if (target.Room is not { } slot || target.Index is not { } index || target.Fingerprint is not { } fingerprint)
            throw new CommandInvalidArgumentsException("Name the object by its room, index and fingerprint (from objects.list), or by its script id, or by its Lua name.");

        IReadOnlyList<ObjectInstance> objects = ObjectList.Of(ResolveRoom(slot));

        // The fingerprint is checked first: an index of an older list can name another object, and nothing is changed then.
        if (!string.Equals(fingerprint, ObjectList.Fingerprint(objects), StringComparison.Ordinal))
            throw new CommandRefusedException("the room changed; list again", PopupType.Warning);

        if (index < 0 || index >= objects.Count)
            throw new CommandInvalidArgumentsException($"Room {slot} has no object with the index {index}; it has {objects.Count} objects.");

        return objects[index];
    }

    /// <summary>Describes an object by its current address, with the fingerprint of the list of its room.</summary>
    /// <param name="instance">The object, which must be part of a room.</param>
    /// <returns>The description.</returns>
    public ObjectResult Describe(ObjectInstance instance)
    {
        Room room = instance.Room ?? throw new CommandRefusedException("The object is not part of a room.", PopupType.Warning);
        int slot = Array.IndexOf(session.Level.Rooms, room);
        IReadOnlyList<ObjectInstance> objects = ObjectList.Of(room);
        int index = -1;

        for (int position = 0; position < objects.Count && index < 0; position++)
        {
            if (ReferenceEquals(objects[position], instance))
                index = position;
        }

        return new ObjectResult(ObjectList.Summarize(instance, slot, index, session.Level.Settings), ObjectList.Fingerprint(objects));
    }

    /// <summary>Reads an object in full: its address, and every value of its kind (the OCB, the Lua name, the color, the flags, the settings of a light, the target of a trigger and so on).</summary>
    /// <param name="instance">The object, which must be part of a room.</param>
    /// <returns>The answer of <c>objects.get</c>.</returns>
    public ObjectDetailsResult Get(ObjectInstance instance)
    {
        var book = new ObjectAddressBook(session.Level);
        ObjectAddressBook.Entry entry = book.Find(instance) ?? throw new CommandRefusedException("The object is not part of a room.", PopupType.Warning);

        return ObjectDetailsReader.Read(session.Level, book, entry);
    }

    // A script id or a Lua name is unique when the editor sets it, but a loaded level or an import can carry a duplicate: the address then names no single object.
    private static ObjectInstance FindOne(IEnumerable<ObjectInstance> matches, string none, string what)
    {
        List<ObjectInstance> found = [.. matches];

        return found.Count switch
        {
            0 => throw new CommandInvalidArgumentsException(none),
            1 => found[0],
            _ => throw new CommandRefusedException($"{found.Count} objects have {what}; use room, index and fingerprint", PopupType.Warning)
        };
    }
}
