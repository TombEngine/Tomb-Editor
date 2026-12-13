using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using TombLib.LevelData;

namespace TombEditor.Tests.RoomStructureUndo;

/// <summary>
/// Renders the structure of a level as text: every slot, room, sector, portal, trigger, object and script ID table
/// entry, with the identity of each instance. Two equal fingerprints mean that the same instances hold the same data.
/// </summary>
internal static class LevelFingerprint
{
    public static string Of(Level level)
    {
        var text = new StringBuilder();

        for (int index = 0; index < level.Rooms.Length; index++)
        {
            if (level.Rooms[index] is { } room)
                AppendRoom(text, level, index, room);
        }

        text.AppendLine("script ids");

        for (int index = 0; index < level.GlobalScriptingIdsTable.Length; index++)
        {
            if (level.GlobalScriptingIdsTable[index] is ObjectInstance instance)
                text.AppendLine($"  {index}: {Describe(level, instance)}");
        }

        return text.ToString();
    }

    public static string Slot(Level level, Room? room)
    {
        if (room is null)
            return "none";

        var index = Array.IndexOf(level.Rooms, room);
        return index >= 0 ? $"#{index}" : $"orphan@{Hash(room)}";
    }

    private static void AppendRoom(StringBuilder text, Level level, int index, Room room)
    {
        text.AppendLine($"room #{index} @{Hash(room)} '{room.Name}' pos={room.Position} size={room.SectorSize} " +
            $"flip={Slot(level, room.AlternateRoom)} base={Slot(level, room.AlternateBaseRoom)} group={room.AlternateGroup}");
        text.AppendLine($"  properties @{Hash(room.Properties)} {DumpMembers(level, room.Properties)} tags=[{string.Join(",", room.Properties.Tags)}]");

        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
                AppendSector(text, level, x, z, room.Sectors[x, z]);
        }

        foreach (var instance in room.Objects)
            text.AppendLine($"  object {Describe(level, instance)}");

        foreach (var line in room.Portals.Concat<ObjectInstance>(room.GhostBlocks).Concat(room.Triggers).Select(item => Describe(level, item)).Order(StringComparer.Ordinal))
            text.AppendLine($"  sector object {line}");
    }

    private static void AppendSector(StringBuilder text, Level level, int x, int z, Sector sector)
    {
        var textures = sector.GetFaceTextures().OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}={Value(level, pair.Value)}");
        var floorSplits = sector.ExtraFloorSplits.Select(split => Value(level, split));
        var ceilingSplits = sector.ExtraCeilingSplits.Select(split => Value(level, split));

        text.AppendLine($"  sector {x},{z} @{Hash(sector)} {sector.Type} {sector.Flags} solid={sector.ForceFloorSolid} " +
            $"floor={Value(level, sector.Floor)} ceiling={Value(level, sector.Ceiling)} " +
            $"fs=[{string.Join(";", floorSplits)}] cs=[{string.Join(";", ceilingSplits)}] tex=[{string.Join(";", textures)}] " +
            $"portals={sector.FloorPortal?.Direction}/{sector.WallPortal?.Direction}/{sector.CeilingPortal?.Direction} " +
            $"wall@{Hash(sector.WallPortal)} floorP@{Hash(sector.FloorPortal)} ceilP@{Hash(sector.CeilingPortal)} ghost@{Hash(sector.GhostBlock)} " +
            $"triggers=[{string.Join(",", sector.Triggers.Select(trigger => Hash(trigger)))}]");
    }

    private static string Describe(Level level, ObjectInstance instance)
        => $"{instance.GetType().Name}@{Hash(instance)} in {Slot(level, instance.Room)} {DumpMembers(level, instance)}";

    // Public fields and properties that hold values, rooms, objects or trigger parameters.
    private static string DumpMembers(Level level, object target)
    {
        var members = new List<string>();
        var flags = BindingFlags.Instance | BindingFlags.Public;

        foreach (var field in target.GetType().GetFields(flags).OrderBy(field => field.Name, StringComparer.Ordinal))
            members.Add($"{field.Name}={Value(level, field.GetValue(target))}");

        foreach (var property in target.GetType().GetProperties(flags).Where(property => property.GetIndexParameters().Length == 0).OrderBy(property => property.Name, StringComparer.Ordinal))
        {
            if (!property.CanRead || property.Name is nameof(ObjectInstance.Room) or "WorldPosition")
                continue;

            object? value;

            try
            {
                value = property.GetValue(target);
            }
            catch (Exception)
            {
                continue;
            }

            if (value is null || value.GetType().IsValueType || value is string or Room or ObjectInstance or ITriggerParameter)
                members.Add($"{property.Name}={Value(level, value)}");
        }

        return string.Join(" ", members);
    }

    private static string Value(Level level, object? value)
    {
        switch (value)
        {
            case null:
                return "null";
            case string or Enum:
                return value.ToString() ?? string.Empty;
            case Room room:
                return Slot(level, room);
            case ObjectInstance instance:
                return $"{instance.GetType().Name}@{Hash(instance)}/{Slot(level, instance.Room)}";
            case IFormattable formattable when value.GetType().IsPrimitive:
                return formattable.ToString(null, CultureInfo.InvariantCulture);
        }

        var type = value.GetType();

        if (type.IsPrimitive)
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;

        if (!type.IsValueType && type != typeof(TombLib.LevelData.SectorStructs.SectorSplit))
            return value is ITriggerParameter ? value.ToString() ?? type.Name : $"{type.Name}@{Hash(value)}";

        var parts = type.GetFields(BindingFlags.Instance | BindingFlags.Public).Select(field => $"{field.Name}:{Value(level, field.GetValue(value))}");
        return "{" + string.Join(",", parts) + "}";
    }

    private static string Hash(object? value)
        => value is null ? "0" : RuntimeHelpers.GetHashCode(value).ToString("x", CultureInfo.InvariantCulture);
}
