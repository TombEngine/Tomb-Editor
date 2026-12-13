using System.Collections;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.LuaProperties;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// A deterministic, readable text form of a <see cref="Level"/> for characterization tests. Every line is self-contained (it names its room, sector or
/// object), so a line based difference of two dumps says what changed without any context lines.
/// </summary>
/// <remarks>
/// <para>
/// The dump holds the level settings, then for each room slot the room, its portals, triggers and ghost blocks, the sectors that differ from a default
/// sector, and the objects. Objects are written from their writable public properties and fields (found by reflection, sorted by name), so a property that
/// is added later shows up in the dump without a change here.
/// </para>
/// <para>
/// The text has no timestamps, hash codes, identifiers or absolute paths. Floats have three decimals. Lists keep their order where the order is data
/// (the triggers of a sector, the objects of a room) and are sorted where it is not (hash sets).
/// </para>
/// </remarks>
public static class LevelTextDump
{
    private static readonly string[] s_excludedMembers =
    [
        "SectorPosition", // Derived from Position or Area.
        "RotationYRadians", // Derived from RotationY.
        "Palette" // Written as a count.
    ];

    private static readonly Dictionary<Type, MemberInfo[]> s_membersByType = [];

    /// <summary>Creates the dump of a level.</summary>
    /// <param name="level">The level.</param>
    public static string Create(Level level)
        => new Writer(level).Write();

    private static MemberInfo[] GetMembers(Type type)
    {
        lock (s_membersByType)
        {
            if (s_membersByType.TryGetValue(type, out MemberInfo[]? cached))
                return cached;

            var members = new List<MemberInfo>();

            foreach (PropertyInfo property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.GetIndexParameters().Length == 0 && property.CanRead && property.SetMethod is { IsPublic: true })
                    members.Add(property);
            }

            foreach (FieldInfo field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (!field.IsInitOnly)
                    members.Add(field);
            }

            MemberInfo[] result = members
                .Where(member => !s_excludedMembers.Contains(member.Name, StringComparer.Ordinal))
                .OrderBy(member => member.Name, StringComparer.Ordinal)
                .ToArray();

            s_membersByType[type] = result;
            return result;
        }
    }

    private static object? GetValue(MemberInfo member, object instance)
        => member is PropertyInfo property ? property.GetValue(instance) : ((FieldInfo)member).GetValue(instance);

    private sealed class Writer
    {
        private readonly Level _level;
        private readonly StringBuilder _text = new();
        private readonly Dictionary<Room, int> _slots = [];
        private readonly Dictionary<ObjectInstance, string> _sectorObjectIds = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<ObjectInstance, int> _objectIndexes = new(ReferenceEqualityComparer.Instance);

        public Writer(Level level)
        {
            _level = level;

            for (int slot = 0; slot < level.Rooms.Length; slot++)
            {
                if (level.Rooms[slot] is { } room)
                    _slots[room] = slot;
            }
        }

        public string Write()
        {
            foreach (Room room in _slots.OrderBy(pair => pair.Value).Select(pair => pair.Key))
                IndexRoom(room);

            WriteSettings();

            foreach ((Room room, int slot) in _slots.OrderBy(pair => pair.Value))
                WriteRoom(room, slot);

            return _text.ToString();
        }

        private void Line(string text)
            => _text.Append(text).Append('\n');

        // Settings

        private void WriteSettings()
        {
            LevelSettings settings = _level.Settings;

            Line("level rooms=" + _slots.Count);

            foreach (MemberInfo member in GetMembers(typeof(LevelSettings)))
            {
                object? value = GetValue(member, settings);

                // The lists of objects are written below; the lists of strings and numbers stay here.
                if (value is IEnumerable and not string and not IEnumerable<string> and not IEnumerable<int>)
                    continue;

                Line("settings " + member.Name + "=" + Format(value));
            }

            Line("settings Palette count=" + settings.Palette.Count);

            for (int i = 0; i < settings.Textures.Count; i++)
            {
                LevelTexture texture = settings.Textures[i];
                Line($"settings texture[{i}] path={Format(texture.Path)} bump={Format(texture.BumpPath)} convert512={Format(texture.Convert512PixelsToDoubleRows)}"
                    + $" magenta={Format(texture.ReplaceMagentaWithTransparency)}");
            }

            for (int i = 0; i < settings.Wads.Count; i++)
                Line($"settings wad[{i}] path={Format(settings.Wads[i].Path)}");

            for (int i = 0; i < settings.SoundCatalogs.Count; i++)
                Line($"settings soundCatalog[{i}] path={Format(settings.SoundCatalogs[i].Path)}");

            for (int i = 0; i < settings.ImportedGeometries.Count; i++)
                Line($"settings importedGeometry[{i}] path={Format(settings.ImportedGeometries[i].Info.Path)}");

            for (int i = 0; i < settings.AutoStaticMeshMerges.Count; i++)
                Line($"settings staticMerge[{i}] {FormatMembers(settings.AutoStaticMeshMerges[i], 1)}");

            for (int i = 0; i < settings.WadSoundPaths.Count; i++)
                Line($"settings soundPath[{i}] path={Format(settings.WadSoundPaths[i].Path)}");

            for (int i = 0; i < settings.AnimatedTextureSets.Count; i++)
                WriteAnimatedTextureSet(i, settings.AnimatedTextureSets[i]);

            for (int i = 0; i < settings.GlobalEventSets.Count; i++)
                WriteEventSet("globalEventSet", i, settings.GlobalEventSets[i]);

            for (int i = 0; i < settings.VolumeEventSets.Count; i++)
                WriteEventSet("volumeEventSet", i, settings.VolumeEventSets[i]);
        }

        private void WriteAnimatedTextureSet(int index, AnimatedTextureSet set)
        {
            Line($"settings animatedTextureSet[{index}] name={Format(set.Name)} type={set.AnimationType} fps={Format(set.Fps)} uvRotate={set.UvRotate}"
                + $" tenDirection={Format(set.TenUvRotateDirection)} tenSpeed={Format(set.TenUvRotateSpeed)} frames={set.Frames.Count}");

            for (int i = 0; i < set.Frames.Count; i++)
            {
                AnimatedTextureFrame frame = set.Frames[i];
                Line($"settings animatedTextureSet[{index}] frame[{i}] texture={FormatTexture(frame.Texture)} uv={Format(frame.TexCoord0)}{Format(frame.TexCoord1)}"
                    + $"{Format(frame.TexCoord2)}{Format(frame.TexCoord3)} repeat={frame.Repeat}");
            }
        }

        private void WriteEventSet(string kind, int index, EventSet set)
        {
            string activators = set is VolumeEventSet volumeSet ? " activators=" + volumeSet.Activators : string.Empty;

            Line($"settings {kind}[{index}] name={Format(set.Name)} folder={Format(set.Folder)} lastUsed={set.LastUsedEvent}{activators}");

            foreach ((EventType type, Event evt) in set.Events.OrderBy(pair => pair.Key))
            {
                Line($"settings {kind}[{index}] event {type} mode={evt.Mode} function={Format(evt.Function)} argument={Format(evt.Argument)}"
                    + $" enabled={Format(evt.Enabled)} callCounter={evt.CallCounter} nodes={evt.Nodes.Count}");
            }
        }

        // Rooms

        private void IndexRoom(Room room)
        {
            for (int i = 0; i < room.Objects.Count; i++)
                _objectIndexes[room.Objects[i]] = i;

            // The ids come from what the object is (kind, direction, area), so adding an object does not renumber the others.
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);

            string Unique(string id)
            {
                counts[id] = counts.GetValueOrDefault(id) + 1;

                return counts[id] == 1 ? id : id + "/" + counts[id];
            }

            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                {
                    Sector sector = room.Sectors[x, z];

                    foreach (TriggerInstance trigger in sector.Triggers)
                    {
                        if (!_sectorObjectIds.ContainsKey(trigger))
                            _sectorObjectIds[trigger] = Unique("trigger[" + Format(trigger.Area) + "]");
                    }

                    foreach (PortalInstance portal in sector.Portals.OrderBy(item => item.Direction))
                    {
                        if (!_sectorObjectIds.ContainsKey(portal))
                            _sectorObjectIds[portal] = Unique("portal[" + portal.Direction + "@" + Format(portal.Area) + "]");
                    }

                    if (sector.GhostBlock is { } ghost && !_sectorObjectIds.ContainsKey(ghost))
                        _sectorObjectIds[ghost] = Unique("ghost[" + Format(ghost.Area) + "]");
                }
            }
        }

        private void WriteRoom(Room room, int slot)
        {
            string prefix = "room[" + slot + "]";
            string alternate = room.AlternateRoom is { } flipped ? "base(flip=" + SlotOf(flipped) + ")"
                : room.AlternateBaseRoom is { } baseRoom ? "flip(base=" + SlotOf(baseRoom) + ")"
                : "none";

            Line($"{prefix} name={Format(room.Name)} position={Format(room.Position)} size={room.NumXSectors}x{room.NumZSectors} alternate={alternate}"
                + $" alternateGroup={room.AlternateGroup}");
            Line($"{prefix} properties {FormatMembers(room.Properties, 1)}");

            WriteSectorObjects(room, prefix);
            WriteSectors(room, prefix);

            for (int i = 0; i < room.Objects.Count; i++)
                Line($"{prefix} obj[{i}] {room.Objects[i].GetType().Name} {FormatMembers(room.Objects[i], 1)}");
        }

        private void WriteSectorObjects(Room room, string prefix)
        {
            foreach ((ObjectInstance instance, string id) in _sectorObjectIds
                .Where(pair => pair.Key.Room == room)
                .OrderBy(pair => pair.Value, StringComparer.Ordinal)
                .Select(pair => (pair.Key, pair.Value)))
            {
                Line($"{prefix} {id} {instance.GetType().Name} {FormatMembers(instance, 1)}");
            }
        }

        private void WriteSectors(Room room, string prefix)
        {
            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                {
                    Sector sector = room.Sectors[x, z];
                    bool isBorder = x == 0 || z == 0 || x == room.NumXSectors - 1 || z == room.NumZSectors - 1;
                    var defaultSector = new Sector(0, Room.DefaultHeight) { Type = isBorder ? SectorType.BorderWall : SectorType.Floor };
                    string core = SectorCore(sector);
                    var textures = sector.GetFaceTextures().Where(pair => pair.Value != TextureArea.None).OrderBy(pair => pair.Key).ToList();
                    bool hasObjects = sector.Triggers.Count > 0 || sector.IsAnyPortal || sector.GhostBlock is not null;

                    if (core == SectorCore(defaultSector) && !hasObjects && textures.Count == 0)
                        continue;

                    var line = new StringBuilder($"{prefix} sector[{x},{z}] {core}");

                    if (sector.IsAnyPortal)
                        line.Append(" portals=[").Append(string.Join(", ", sector.Portals.OrderBy(item => item.Direction).Select(item => _sectorObjectIds[item]))).Append(']');

                    if (sector.GhostBlock is { } ghost)
                        line.Append(" ghost=").Append(_sectorObjectIds[ghost]);

                    if (sector.Triggers.Count > 0)
                        line.Append(" triggers=[").Append(string.Join(", ", sector.Triggers.Select(item => _sectorObjectIds[item]))).Append(']');

                    Line(line.ToString());

                    foreach ((SectorFace face, TextureArea texture) in textures)
                        Line($"{prefix} sector[{x},{z}] face {face} {FormatTextureArea(texture)}");
                }
            }
        }

        private string SectorCore(Sector sector)
        {
            var core = new StringBuilder($"type={sector.Type} flags={sector.Flags} solid={Format(sector.ForceFloorSolid)} floor={FormatSurface(sector.Floor)}"
                + $" ceiling={FormatSurface(sector.Ceiling)}");

            for (int i = 0; i < sector.ExtraFloorSplits.Count; i++)
                core.Append($" floorSplit[{i}]={FormatSplit(sector.ExtraFloorSplits[i])}");

            for (int i = 0; i < sector.ExtraCeilingSplits.Count; i++)
                core.Append($" ceilingSplit[{i}]={FormatSplit(sector.ExtraCeilingSplits[i])}");

            return core.ToString();
        }

        // Values

        private string FormatMembers(object instance, int depth)
        {
            var parts = new List<string>();

            foreach (MemberInfo member in GetMembers(instance.GetType()))
                parts.Add(member.Name + "=" + Format(GetValue(member, instance), depth));

            return string.Join(" ", parts);
        }

        private string Format(object? value, int depth = 0)
        {
            switch (value)
            {
                case null:
                    return "null";

                case string text:
                    return "'" + text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "\\'", StringComparison.Ordinal)
                        .Replace("\r", "\\r", StringComparison.Ordinal).Replace("\n", "\\n", StringComparison.Ordinal) + "'";

                case bool flag:
                    return flag ? "true" : "false";

                case float single:
                    return FormatFloat(single);

                case double number:
                    return FormatFloat(number);

                case Enum item:
                    return item.ToString();

                case byte or sbyte or short or ushort or int or uint or long or ulong:
                    return Convert.ToString(value, CultureInfo.InvariantCulture)!;

                case Vector2 vector2:
                    return "(" + FormatFloat(vector2.X) + "," + FormatFloat(vector2.Y) + ")";

                case Vector3 vector3:
                    return "(" + FormatFloat(vector3.X) + "," + FormatFloat(vector3.Y) + "," + FormatFloat(vector3.Z) + ")";

                case VectorInt2 vectorInt2:
                    return "(" + vectorInt2.X + "," + vectorInt2.Y + ")";

                case VectorInt3 vectorInt3:
                    return "(" + vectorInt3.X + "," + vectorInt3.Y + "," + vectorInt3.Z + ")";

                case RectangleInt2 area:
                    return "(" + area.X0 + "," + area.Y0 + ")-(" + area.X1 + "," + area.Y1 + ")";

                case Rectangle2 rectangle:
                    return Format(rectangle.Start) + "-" + Format(rectangle.End);

                case SectorSurface surface:
                    return FormatSurface(surface);

                case SectorSplit split:
                    return FormatSplit(split);

                case TextureArea textureArea:
                    return FormatTextureArea(textureArea);

                case Texture texture:
                    return FormatTexture(texture);

                case Room room:
                    return "room#" + SlotOf(room);

                case ObjectInstance instance:
                    return FormatObjectReference(instance);

                case TriggerParameterUshort parameter:
                    return "ushort(" + parameter.Key + ")";

                case TriggerParameterString parameter:
                    return "string(" + Format(parameter.Value) + ")";

                case ITriggerParameter parameter:
                    return "<" + parameter.GetType().Name + ">";

                case WadMoveableId moveableId:
                    return "moveable#" + moveableId.TypeId;

                case WadStaticId staticId:
                    return "static#" + staticId.TypeId;

                case EventSet eventSet:
                    return FormatEventSetReference(eventSet);

                case LuaPropertyContainer container:
                    return "{" + string.Join(", ", container.GetAll().OrderBy(pair => pair.Key, StringComparer.Ordinal)
                        .Select(pair => pair.Key + "=" + Format(pair.Value))) + "}";

                case IDictionary dictionary:
                    return "{" + string.Join(", ", dictionary.Keys.Cast<object>().Select(key => Format(key) + "=" + Format(dictionary[key], depth + 1))
                        .OrderBy(item => item, StringComparer.Ordinal)) + "}";

                case IEnumerable sequence:
                {
                    IEnumerable<string> items = sequence.Cast<object?>().Select(item => Format(item, depth + 1));

                    if (value.GetType().Name.StartsWith("HashSet", StringComparison.Ordinal))
                        items = items.OrderBy(item => item, StringComparer.Ordinal);

                    return "[" + string.Join(", ", items) + "]";
                }
            }

            Type type = value.GetType();

            if (depth < 3 && IsPlainData(type))
                return type.Name + "{" + FormatMembers(value, depth + 1) + "}";

            return "<" + type.Name + ">";
        }

        private static bool IsPlainData(Type type)
            => (type.IsClass || type.IsValueType) && type.Namespace?.StartsWith("Tomb", StringComparison.Ordinal) == true;

        private static string FormatFloat(double value)
        {
            if (double.IsNaN(value))
                return "NaN";

            if (double.IsInfinity(value))
                return value > 0.0 ? "Infinity" : "-Infinity";

            // Adding zero turns negative zero into zero.
            return (Math.Round(value, 3, MidpointRounding.AwayFromZero) + 0.0).ToString("0.000", CultureInfo.InvariantCulture);
        }

        private string FormatSurface(SectorSurface surface)
            => $"(XnZp={surface.XnZp} XpZp={surface.XpZp} XpZn={surface.XpZn} XnZn={surface.XnZn} diagonal={surface.DiagonalSplit} toggled={Format(surface.SplitDirectionToggled)})";

        private static string FormatSplit(SectorSplit split)
            => $"(XnZp={split.XnZp} XpZp={split.XpZp} XpZn={split.XpZn} XnZn={split.XnZn})";

        private string FormatTexture(Texture? texture)
        {
            if (texture is null)
                return "none";

            if (texture is TextureInvisible)
                return "invisible";

            int index = _level.Settings.Textures.FindIndex(item => ReferenceEquals(item, texture));

            return index >= 0 ? "texture#" + index : "<" + texture.GetType().Name + ">";
        }

        private string FormatTextureArea(TextureArea area)
        {
            if (area == TextureArea.None)
                return "tex=none";

            if (area.TextureIsInvisible)
                return "tex=invisible";

            return $"tex={FormatTexture(area.Texture)} uv={Format(area.TexCoord0)}{Format(area.TexCoord1)}{Format(area.TexCoord2)}{Format(area.TexCoord3)}"
                + $" parent={Format(area.ParentArea)} blend={area.BlendMode} doubleSided={Format(area.DoubleSided)}";
        }

        private string FormatEventSetReference(EventSet eventSet)
        {
            int index = _level.Settings.VolumeEventSets.FindIndex(item => ReferenceEquals(item, eventSet));

            if (index >= 0)
                return "volumeEventSet#" + index;

            index = _level.Settings.GlobalEventSets.FindIndex(item => ReferenceEquals(item, eventSet));

            return index >= 0 ? "globalEventSet#" + index : "<detached " + eventSet.GetType().Name + " " + Format(eventSet.Name) + ">";
        }

        private string FormatObjectReference(ObjectInstance instance)
        {
            string type = instance.GetType().Name;

            if (instance.Room is not { } room || !_slots.TryGetValue(room, out int slot))
                return "detached:" + type;

            if (_sectorObjectIds.TryGetValue(instance, out string? id))
                return $"room#{slot}.{id}";

            if (instance is PositionBasedObjectInstance && _objectIndexes.TryGetValue(instance, out int index))
                return $"room#{slot}.obj#{index}";

            return $"stale:{type}@room#{slot}";
        }

        private string SlotOf(Room room)
            => _slots.TryGetValue(room, out int slot) ? slot.ToString(CultureInfo.InvariantCulture) : "?";
    }
}
