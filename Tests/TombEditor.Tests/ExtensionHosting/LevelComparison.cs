#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using TestSupport;
using TombEditor.Extensions;
using TombLib.Extensions;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>
/// What an extension reads of a level, kept to check that the editor names everything that is different later (<see cref="IOpenLevel.GetChangesSinceAsync"/>).
/// </summary>
internal sealed class LevelComparison
{
    private static readonly JsonSerializerOptions s_options = new() { IncludeFields = true, NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals };

    private readonly LevelContent _content;
    private readonly Dictionary<RoomId, string> _rooms;
    private readonly Dictionary<ObjectId, string> _objects;
    private readonly Dictionary<LevelParts, string> _parts;

    private LevelComparison(LevelEditRig rig)
    {
        IOpenLevel level = rig.Extension;

        _content = level.ReadAsync().Result!;
        _rooms = _content.Rooms.ToDictionary(static room => room.Id, room => Write(room) + Write(level.ReadSectorsAsync(room.Id).Result! with { Revision = 0 })
            + Write(rig.Services.GetForExtension<ILevelAddedFaces>().ReadAsync(room.Id).Result! with { Revision = 0 }));
        _objects = _content.Objects.ToDictionary(static instance => instance.Id, static instance => Write(instance with { Description = string.Empty }) + Write((object?)instance.Settings));

        _parts = new Dictionary<LevelParts, string>
        {
            [LevelParts.RoomList] = Write(_content.Rooms.Select(static room => (room.Id, room.Number))) + Write(_content.CompiledRooms),
            [LevelParts.Objects] = string.Concat(_objects.OrderBy(static instance => instance.Key.Number)),
            [LevelParts.Files] = Write(_content.Files),
            [LevelParts.AnimatedTextures] = Write(_content.AnimatedTextures),
            [LevelParts.EventSets] = Write(rig.Services.GetForExtension<ILevelEventSets>().ReadAsync().Result!.Sets),
            [LevelParts.Settings] = Write(_content.Setup) + _content.Engine + _content.FileName
        };
    }

    /// <summary>Reads a level.</summary>
    public static LevelComparison Read(LevelEditRig rig)
        => new(rig);

    /// <summary>Checks that everything that is different now is named.</summary>
    /// <returns>What is named.</returns>
    public LevelChanges AssertNamed(LevelEditRig rig)
    {
        // Asked first, as an extension does.
        LevelChanges changes = rig.Extension.GetChangesSinceAsync(_content.Revision).Result!;
        var now = new LevelComparison(rig);

        Assert.AreEqual(rig.Extension.Revision, changes.Revision);
        AssertNamed(_rooms, now._rooms, changes.Rooms.Contains, "room");
        AssertNamed(_objects, now._objects, changes.Objects.Contains, "object");
        AssertNamed(_parts, now._parts, part => changes.Parts.HasFlag(part), "part");

        return changes;
    }

    private static void AssertNamed<T>(Dictionary<T, string> before, Dictionary<T, string> now, System.Func<T, bool> isNamed, string what) where T : notnull
    {
        foreach (T key in before.Keys.Union(now.Keys))
        {
            string was = before.GetValueOrDefault(key, string.Empty);
            string isNow = now.GetValueOrDefault(key, string.Empty);

            if (was != isNow && !isNamed(key))
                Assert.Fail($"The {what} {key} changed and is not named.\n{ShowDifference(was, isNow)}\n{ShowDifference(isNow, was)}");
        }
    }

    // A room is a long text, so only the place that differs is shown.
    private static string ShowDifference(string text, string other)
    {
        int start = System.Math.Max(0, text.AsSpan().CommonPrefixLength(other) - 60);

        return text.Substring(start, System.Math.Min(200, text.Length - start));
    }

    // As an object, so that each kind of settings is written with all that it has.
    private static string Write(object? value)
        => JsonSerializer.Serialize(value, s_options);
}
