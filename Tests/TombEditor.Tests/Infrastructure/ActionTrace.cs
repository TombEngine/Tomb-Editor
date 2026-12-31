using System.Globalization;
using System.Text;
using TombEditor.Commands;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.Workbench.Commands;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// Writes down everything that an action of the editor does, as text for a golden: the events in their order, the refusal, the undo steps with the name of the newest, the selection, the editing
/// action, and the rooms that the action changed, made or removed.
/// </summary>
internal static class ActionTrace
{
    /// <summary>Runs an action and describes what it did.</summary>
    /// <param name="workspace">The workspace.</param>
    /// <param name="action">The action; what it returns is written too, unless it is <see langword="null"/>.</param>
    /// <returns>The lines, each with a line ending.</returns>
    public static string Of(Workspace workspace, Func<object?> action)
    {
        var text = new StringBuilder();
        Dictionary<int, string> before = DescribeRooms(workspace.Level);
        int steps = CountSteps(workspace);
        object? result = null;
        string? failure = null;

        foreach (string line in HeardMessages.Of(workspace, () =>
        {
            try
            {
                result = action();
            }
            catch (CommandRefusedException refusal)
            {
                failure = $"refused {refusal.Popup}: {refusal.Message.ReplaceLineEndings("|")}";
            }
        }))
        {
            text.Append("  ").AppendLine(line);
        }

        if (failure is not null)
            text.Append("  ").AppendLine(failure);

        // How a command ended is for its caller. The log has what the user is told.
        if (result is not null and not CommandEnd)
            text.Append("  returns ").AppendLine(Describe(result));

        int pushed = CountSteps(workspace) - steps;

        if (pushed != 0)
            text.AppendLine(CultureInfo.InvariantCulture, $"  undo steps {pushed}, newest '{workspace.Undo.Bridge.NextUndoDescription}'");

        text.AppendLine($"  selected rooms [{string.Join(", ", workspace.Selection.Rooms.Select(room => room.Name))}] object {Describe(workspace.Selection.Object)}"
            + $" sectors {(workspace.Selection.Sectors.Valid ? workspace.Selection.Sectors.Bounds.ToString() : "none")} action {workspace.Modes.Action?.GetType().Name ?? "none"}");

        Dictionary<int, string> after = DescribeRooms(workspace.Level);

        foreach (int slot in before.Keys.Union(after.Keys).Order())
        {
            string? old = before.GetValueOrDefault(slot);
            string? present = after.GetValueOrDefault(slot);

            if (old == present)
                continue;

            text.AppendLine(CultureInfo.InvariantCulture, $"  #{slot} {(old is null ? "made" : present is null ? "removed" : "changed")}{present}");
        }

        return text.ToString();
    }

    private static int CountSteps(Workspace workspace)
        => workspace.Undo.Bridge.History.UndoDescriptions.Count;

    private static string Describe(object? value)
        => value switch
        {
            null => "nothing",
            Room room => room.Name,
            IEnumerable<Room> rooms => $"[{string.Join(", ", rooms.Select(room => room.Name))}]",
            ObjectInstance instance => DescribeObject(instance),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
        };

    private static string DescribeObject(ObjectInstance instance)
        => instance switch
        {
            ObjectGroup group => $"ObjectGroup({string.Join(" ", group.Select(DescribeObject))})",
            PortalInstance portal => $"Portal {portal.Direction} {portal.Area} to '{portal.AdjoiningRoom.Name}' {portal.Opacity} {portal.Effect}",
            TriggerInstance trigger => $"Trigger {trigger.Area} {trigger.TriggerType} {trigger.TargetType} {trigger.Target?.GetType().Name} {(trigger.Target as Room)?.Name}",
            SectorBasedObjectInstance sectors => $"{sectors.GetType().Name} {sectors.Area}",
            PositionBasedObjectInstance placed => $"{placed.GetType().Name} {string.Create(CultureInfo.InvariantCulture, $"{placed.Position}")}{DescribeTransform(placed)}{(placed is IHasScriptID { ScriptId: { } id } ? $" id {id}" : null)}",
            _ => instance.GetType().Name
        };

    private static string DescribeTransform(PositionBasedObjectInstance instance)
    {
        FormattableString rotation = $"{(instance is IRotateableY y ? $" y{y.RotationY:0.##}" : null)}{(instance is IRotateableYX x ? $" x{x.RotationX:0.##}" : null)}{(instance is IRotateableYXRoll roll ? $" r{roll.Roll:0.##}" : null)}";
        FormattableString size = $"{(instance is IScaleable scale ? $" scale {scale.Scale:0.###}" : null)}{(instance is ISizeable sized ? $" size {sized.Size}" : null)}{(instance is IColorable color ? $" color {color.Color}" : null)}";

        return FormattableString.Invariant(rotation) + FormattableString.Invariant(size);
    }

    private static Dictionary<int, string> DescribeRooms(Level level)
    {
        var rooms = new Dictionary<int, string>();

        for (int slot = 0; slot < level.Rooms.Length; slot++)
        {
            if (level.Rooms[slot] is { } room)
                rooms.Add(slot, DescribeRoom(room));
        }

        return rooms;
    }

    private static string DescribeRoom(Room room)
    {
        var text = new StringBuilder();

        text.Append(CultureInfo.InvariantCulture, $" '{room.Name}' at {room.Position} size {room.SectorSize} heights {room.GetLowestCorner()}..{room.GetHighestCorner()} sectors {HashSectors(room):x8}");
        text.Append(CultureInfo.InvariantCulture, $" flip '{room.AlternateRoom?.Name}' base '{room.AlternateBaseRoom?.Name}' group {room.AlternateGroup} locked {room.Properties.Locked}");
        text.Append(CultureInfo.InvariantCulture, $" {room.Properties.Type}:{room.Properties.TypeStrength}{DescribeFlags(room.Properties)} ambient {room.Properties.AmbientLight} relight {room.PendingRelight} vertices {room.Drawn.Positions.Count}");

        foreach (string line in room.AnyObjects.Select(DescribeObject).Order(StringComparer.Ordinal))
            text.AppendLine().Append("      ").Append(line);

        return text.ToString();
    }

    private static string DescribeFlags(RoomProperties properties)
        => (properties.FlagCold ? " cold" : null) + (properties.FlagDamage ? " damage" : null) + (properties.FlagOutside ? " outside" : null) + (properties.FlagHorizon ? " sky" : null);

    // The type, the flags, the heights, the splits, the diagonals and the textured faces of every sector.
    private static uint HashSectors(Room room)
    {
        uint hash = 2166136261;

        void Add(int value)
        {
            for (int shift = 0; shift < 32; shift += 8)
                hash = (hash ^ (byte)(value >> shift)) * 16777619;
        }

        foreach (Sector sector in room.Sectors)
        {
            Add((int)sector.Type);
            Add((int)sector.Flags);
            Add((int)sector.Floor.DiagonalSplit);
            Add((int)sector.Ceiling.DiagonalSplit);

            foreach (SectorVerticalPart part in sector.GetVerticals())
            {
                Add((int)part);

                for (SectorEdge edge = 0; edge < SectorEdge.Count; edge++)
                    Add(sector.GetHeight(part, edge));
            }

            foreach (SectorFace face in sector.GetFaceTextures().Keys.Order())
                Add((int)face);
        }

        return hash;
    }
}
