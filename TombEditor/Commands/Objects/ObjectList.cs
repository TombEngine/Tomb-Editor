#nullable enable

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using TombLib.LevelData;

namespace TombEditor.Commands.Objects;

/// <summary>
/// The object list of a room as an agent sees it, and its fingerprint. The list is the objects with a position (the list of the room, in its own order), then the portals, the triggers and the ghost blocks.
/// </summary>
/// <remarks>
/// The fingerprint is computed on demand from the count and the identity, the kind and the position of each object (the sectors of a sector based object), so no counter has to be kept in step with the
/// many paths that add and delete objects. The identity is a serial number that an object gets the first time it is fingerprinted: two objects of one kind at one position
/// (the normal case for two objects placed in one sector) are told apart, and an undo that puts an object back at another index changes the fingerprint.
/// </remarks>
internal static class ObjectList
{
    private const string InstanceSuffix = "Instance";

    private static readonly ConditionalWeakTable<ObjectInstance, StrongBox<long>> s_identities = new();

    private static long s_lastIdentity;

    /// <summary>Gets the object list of a room.</summary>
    /// <param name="room">The room.</param>
    /// <returns>The objects in the order of their indexes.</returns>
    public static IReadOnlyList<ObjectInstance> Of(Room room)
        => [.. room.Objects, .. room.Portals, .. room.Triggers, .. room.GhostBlocks];

    /// <summary>Gets the kind of an object: its type, without the suffix and in camel case.</summary>
    /// <param name="instance">The object.</param>
    /// <returns>The kind, for example <c>flybyCamera</c>.</returns>
    public static string KindOf(ObjectInstance instance)
    {
        string name = instance.GetType().Name;

        if (name.EndsWith(InstanceSuffix, StringComparison.Ordinal) && name.Length > InstanceSuffix.Length)
            name = name[..^InstanceSuffix.Length];

        return char.ToLowerInvariant(name[0]) + name[1..];
    }

    /// <summary>Describes an object as <c>objects.list</c> shows it.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="slot">The slot of its room.</param>
    /// <param name="index">Its index in the object list of the room.</param>
    /// <param name="settings">The settings of the level, whose wads tell whether the object is missing.</param>
    /// <returns>The summary.</returns>
    public static ObjectSummary Summarize(ObjectInstance instance, int slot, int index, LevelSettings settings)
    {
        ObjectPosition? position = null;
        SectorArea? area = null;

        switch (instance)
        {
            case PositionBasedObjectInstance positioned:
                position = new ObjectPosition(positioned.Position.X, positioned.Position.Y, positioned.Position.Z);
                break;

            case SectorBasedObjectInstance sectored:
                area = new SectorArea(sectored.Area.X0, sectored.Area.Y0, sectored.Area.X1, sectored.Area.Y1);
                break;
        }

        return new ObjectSummary(
            slot,
            index,
            KindOf(instance),
            instance.ToString() ?? string.Empty,
            position,
            area,
            (instance as IHasScriptID)?.ScriptId,
            instance is IHasLuaName { LuaName: { Length: > 0 } luaName } ? luaName : null,
            IsMissing(instance, settings));
    }

    /// <summary>Tells whether an object is missing: a moveable or a static mesh that the wads of the level lack, or an imported geometry without a model.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="settings">The settings of the level.</param>
    /// <returns><see langword="true"/> when the object is missing.</returns>
    public static bool IsMissing(ObjectInstance instance, LevelSettings settings)
        => instance switch
        {
            ImportedGeometryInstance geometry => geometry.Model is null,
            MoveableInstance moveable => settings.WadTryGetMoveable(moveable.WadObjectId) is null,
            StaticInstance staticMesh => settings.WadTryGetStatic(staticMesh.WadObjectId) is null,
            _ => false
        };

    /// <summary>Computes the fingerprint of an object list.</summary>
    /// <param name="objects">The list.</param>
    /// <returns>Sixteen hexadecimal digits.</returns>
    public static string Fingerprint(IReadOnlyList<ObjectInstance> objects)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        Append(hash, objects.Count);

        foreach (ObjectInstance instance in objects)
        {
            hash.AppendData(BitConverter.GetBytes(IdentityOf(instance)));
            hash.AppendData(Encoding.UTF8.GetBytes(KindOf(instance)));
            Append(hash, -1);

            switch (instance)
            {
                case PositionBasedObjectInstance positioned:
                    Vector3 position = positioned.Position;

                    Append(hash, BitConverter.SingleToInt32Bits(position.X));
                    Append(hash, BitConverter.SingleToInt32Bits(position.Y));
                    Append(hash, BitConverter.SingleToInt32Bits(position.Z));
                    break;

                case SectorBasedObjectInstance sectored:
                    Append(hash, sectored.Area.X0);
                    Append(hash, sectored.Area.Y0);
                    Append(hash, sectored.Area.X1);
                    Append(hash, sectored.Area.Y1);
                    break;
            }
        }

        return Convert.ToHexString(hash.GetHashAndReset().AsSpan(0, 8)).ToLowerInvariant();
    }

    private static long IdentityOf(ObjectInstance instance)
        => s_identities.GetValue(instance, static _ => new StrongBox<long>(Interlocked.Increment(ref s_lastIdentity))).Value;

    private static void Append(IncrementalHash hash, int value)
        => hash.AppendData(BitConverter.GetBytes(value));
}
