using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.LevelData.VisualScripting;
using TombLib.LuaProperties;
using TombLib.Utils;
using TombLib.Wad;

namespace TestSupport;

/// <summary>What <see cref="LevelTextDump"/> writes.</summary>
public sealed record LevelDumpOptions
{
    /// <summary>Gets the options that write everything, including the state of the user interface that is stored with the level.</summary>
    public static LevelDumpOptions Full { get; } = new();

    /// <summary>
    /// Gets the options that leave out the state of the user interface that an undo does not restore and that is no level data: the selected corner and
    /// surface of a ghost block, the last selected room, the collapsed event set folders, the favorites, the last used event of an event set and the
    /// positions of the nodes on the node editor screen. The undo round trips compare dumps made with these options.
    /// </summary>
    public static LevelDumpOptions WithoutUiState { get; } = new() { IncludeUiState = false };

    /// <summary>Gets a value that says whether the state of the user interface is written.</summary>
    public bool IncludeUiState { get; init; } = true;
}

/// <summary>
/// A deterministic, readable text form of a <see cref="Level"/> for characterization tests. Every line is self-contained (it names its room, sector or
/// object), so a line based difference of two dumps says what changed without any context lines.
/// </summary>
/// <remarks>
/// <para>
/// The dump holds the level settings, then for each room slot the room, its portals, triggers and ghost blocks, the sectors that differ from a default
/// sector, the objects, and a checksum of the geometry that the room built. Objects are written from their writable public properties and fields (found
/// by reflection, sorted by name), so a property that is added later shows up in the dump without a change here.
/// </para>
/// <para>
/// The text has no timestamps, hash codes, identifiers or absolute paths. Every number is written with the invariant culture, whatever the culture of the
/// thread is (some cultures write the minus sign as U+2212); floats have three decimals. Lists keep their order where the order is data (the triggers of
/// a sector, the objects of a room) and are sorted where it is not (hash sets). The geometry checksum is made from the CPU side lists of the room
/// geometry (vertex positions, editor UVs, texture areas of the triangles), so it needs no graphics device.
/// </para>
/// </remarks>
public static class LevelTextDump
{
    private static readonly string[] s_excludedMembers =
    [
        "SectorPosition", // Derived from Position or Area.
        "RotationYRadians", // Derived from RotationY.
        "Palette" // Written as a checksum.
    ];

    private static readonly string[] s_uiStateMembers =
    [
        "SelectedCorner", // Ghost block.
        "SelectedFloor", // Ghost block.
        "LastSelectedRoom", // Level settings.
        "CollapsedGlobalEventSetFolders",
        "CollapsedVolumeEventSetFolders",
        "Favorites",
        "LastUsedEvent", // Event set (a field, written separately).
        "NodePosition", // Event (a field).
        "ScreenPosition" // Trigger node.
    ];

    private static readonly Dictionary<(Type Type, bool UiState), MemberInfo[]> s_membersByType = [];

    /// <summary>Creates the full dump of a level.</summary>
    /// <param name="level">The level.</param>
    public static string Create(Level level)
        => Create(level, LevelDumpOptions.Full);

    /// <summary>Creates the dump of a level.</summary>
    /// <param name="level">The level.</param>
    /// <param name="options">What to write.</param>
    public static string Create(Level level, LevelDumpOptions options)
    {
        CultureInfo previous = CultureInfo.CurrentCulture;

        // Every interpolated number of the writer is invariant too.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        try
        {
            return new Writer(level, options).Write();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private static MemberInfo[] GetMembers(Type type, bool uiState)
    {
        lock (s_membersByType)
        {
            if (s_membersByType.TryGetValue((type, uiState), out MemberInfo[]? cached))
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
                .Where(member => uiState || !s_uiStateMembers.Contains(member.Name, StringComparer.Ordinal))
                .OrderBy(member => member.Name, StringComparer.Ordinal)
                .ToArray();

            s_membersByType[(type, uiState)] = result;
            return result;
        }
    }

    private static object? GetValue(MemberInfo member, object instance)
        => member is PropertyInfo property ? property.GetValue(instance) : ((FieldInfo)member).GetValue(instance);

    private sealed class Writer
    {
        private readonly Level _level;
        private readonly bool _uiState;
        private readonly StringBuilder _text = new();
        private readonly Dictionary<Room, int> _slots = [];
        private readonly Dictionary<ObjectInstance, string> _sectorObjectIds = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<ObjectInstance, int> _objectIndexes = new(ReferenceEqualityComparer.Instance);

        public Writer(Level level, LevelDumpOptions options)
        {
            _level = level;
            _uiState = options.IncludeUiState;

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

            foreach (MemberInfo member in GetMembers(typeof(LevelSettings), _uiState))
            {
                object? value = GetValue(member, settings);

                // The lists of objects are written below; the lists of strings and numbers stay here.
                if (value is IEnumerable and not string and not IEnumerable<string> and not IEnumerable<int>)
                    continue;

                Line("settings " + member.Name + "=" + Format(value));
            }

            if (!settings.IgnoredFindings.IsEmpty)
                Line("settings IgnoredFindings=" + Format(settings.IgnoredFindings));

            Line("settings Palette " + TextChecksum.OfLines(settings.Palette.Select(color => $"{color.R},{color.G},{color.B},{color.A}")));

            for (int i = 0; i < settings.Textures.Count; i++)
                WriteTexture(i, settings.Textures[i]);

            for (int i = 0; i < settings.Wads.Count; i++)
                Line($"settings wad[{i}] path={Format(settings.Wads[i].Path)}");

            for (int i = 0; i < settings.SoundCatalogs.Count; i++)
                Line($"settings soundCatalog[{i}] path={Format(settings.SoundCatalogs[i].Path)}");

            for (int i = 0; i < settings.ImportedGeometries.Count; i++)
                Line($"settings importedGeometry[{i}] {FormatMembers(settings.ImportedGeometries[i].Info, 1)}");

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

        private void WriteTexture(int index, LevelTexture texture)
        {
            Line($"settings texture[{index}] path={Format(texture.Path)} bump={Format(texture.BumpPath)} convert512={Format(texture.Convert512PixelsToDoubleRows)}"
                + $" magenta={Format(texture.ReplaceMagentaWithTransparency)}");

            var footSteps = new List<string>();
            var bumps = new List<string>();

            for (int y = 0; y < texture.FootStepSoundHeight; y++)
            {
                for (int x = 0; x < texture.FootStepSoundWidth; x++)
                    footSteps.Add($"{x},{y}={texture.GetFootStepSound(x, y)}");
            }

            for (int y = 0; y < texture.BumpMappingHeight; y++)
            {
                for (int x = 0; x < texture.BumpMappingWidth; x++)
                    bumps.Add($"{x},{y}={texture.GetBumpMapLevel(x, y)}");
            }

            Line($"settings texture[{index}] footSteps={texture.FootStepSoundWidth}x{texture.FootStepSoundHeight} {TextChecksum.OfLines(footSteps)}"
                + $" nonDefault=[{string.Join(", ", footSteps.Where(item => !item.EndsWith("=Mud", StringComparison.Ordinal)))}]");
            Line($"settings texture[{index}] bumpMaps={texture.BumpMappingWidth}x{texture.BumpMappingHeight} {TextChecksum.OfLines(bumps)}"
                + $" nonDefault=[{string.Join(", ", bumps.Where(item => !item.EndsWith("=None", StringComparison.Ordinal)))}]");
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
            string lastUsed = _uiState ? " lastUsed=" + set.LastUsedEvent : string.Empty;

            Line($"settings {kind}[{index}] name={Format(set.Name)} folder={Format(set.Folder)}{lastUsed}{activators}");

            foreach ((EventType type, Event evt) in set.Events.OrderBy(pair => pair.Key))
            {
                string position = _uiState ? " nodePosition=" + Format(evt.NodePosition) : string.Empty;

                Line($"settings {kind}[{index}] event {type} mode={evt.Mode} function={Format(evt.Function)} argument={Format(evt.Argument)}"
                    + $" enabled={Format(evt.Enabled)} callCounter={evt.CallCounter} nodes={evt.Nodes.Count}{position}");

                WriteNodes($"settings {kind}[{index}] event {type}", evt.Nodes);
            }
        }

        private void WriteNodes(string prefix, List<TriggerNode> roots)
        {
            List<TriggerNode> nodes = TriggerNode.LinearizeNodes(roots);

            string Reference(TriggerNode? node)
                => node is null ? "none" : nodes.FindIndex(item => ReferenceEquals(item, node)) is var index and >= 0 ? "#" + index : "<outside>";

            for (int i = 0; i < nodes.Count; i++)
            {
                TriggerNode node = nodes[i];
                string arguments = string.Join(", ", node.Arguments.Select(argument => Format(argument.Name) + "=" + Format(argument.Value)));
                string members = FormatMembers(node, 1, "Else", "Next", "Previous");
                string elseNode = node is TriggerNodeCondition condition ? " else=" + Reference(condition.Else) : string.Empty;

                Line($"{prefix} node[{i}] {node.GetType().Name} {members} arguments=[{arguments}] previous={Reference(node.Previous)} next={Reference(node.Next)}{elseNode}");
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
            Line($"{prefix} geometry {DescribeGeometry(room)}");

            if (!room.IgnoredFindings.IsEmpty)
                Line($"{prefix} ignoredFindings {Format(room.IgnoredFindings)}");

            WriteSectorObjects(room, prefix);
            WriteSectors(room, prefix);

            for (int i = 0; i < room.Objects.Count; i++)
                Line($"{prefix} obj[{i}] {room.Objects[i].GetType().Name} {FormatMembers(room.Objects[i], 1)}");
        }

        // The geometry that the room built (vertices, UVs and the texture of each triangle) shows a change that was not followed by a rebuild.
        private string DescribeGeometry(Room room)
        {
            RoomFaces faces = room.Drawn;
            TextureArea[] triangles = faces.TriangleTextures();
            string positions = TextChecksum.OfLines(faces.Positions.Select(position => Format(position)));
            string uvs = TextChecksum.OfLines(faces.EditorCoordinates.Select(uv => Format(uv)));
            string textures = TextChecksum.OfLines(triangles.Select(FormatTextureArea));

            return $"vertices={faces.Positions.Count} triangles={triangles.Length} positions=({positions}) uvs=({uvs}) textures=({textures})";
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

        private string FormatMembers(object instance, int depth, params string[] skipped)
        {
            var parts = new List<string>();

            foreach (MemberInfo member in GetMembers(instance.GetType(), _uiState))
            {
                if (!skipped.Contains(member.Name, StringComparer.Ordinal))
                    parts.Add(member.Name + "=" + Format(GetValue(member, instance), depth));
            }

            // It has no setter, and only a ghost block with a diagonal of its own can have one.
            if (instance is GhostBlockInstance { HasWallHalf: true })
                parts.Add("HasWallHalf=True");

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
                    return FormatFloat((float)number);

                case Enum item:
                    return item.ToString();

                case byte or sbyte or short or ushort or int or uint or long or ulong:
                    return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;

                case Vector2 vector2:
                    return "(" + FormatFloat(vector2.X) + "," + FormatFloat(vector2.Y) + ")";

                case Vector3 vector3:
                    return "(" + FormatFloat(vector3.X) + "," + FormatFloat(vector3.Y) + "," + FormatFloat(vector3.Z) + ")";

                case VectorInt2 vectorInt2:
                    return "(" + Invariant.I(vectorInt2.X) + "," + Invariant.I(vectorInt2.Y) + ")";

                case VectorInt3 vectorInt3:
                    return "(" + Invariant.I(vectorInt3.X) + "," + Invariant.I(vectorInt3.Y) + "," + Invariant.I(vectorInt3.Z) + ")";

                case RectangleInt2 area:
                    return "(" + Invariant.I(area.X0) + "," + Invariant.I(area.Y0) + ")-(" + Invariant.I(area.X1) + "," + Invariant.I(area.Y1) + ")";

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
                    return "ushort(" + Invariant.I(parameter.Key) + ")";

                case TriggerParameterString parameter:
                    return "string(" + Format(parameter.Value) + ")";

                case ITriggerParameter parameter:
                    return "<" + parameter.GetType().Name + ">";

                case WadMoveableId moveableId:
                    return "moveable#" + Invariant.I(moveableId.TypeId);

                case WadStaticId staticId:
                    return "static#" + Invariant.I(staticId.TypeId);

                case ImportedGeometry geometry:
                    return FormatImportedGeometryReference(geometry);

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

        // The largest and smallest float are the markers of an unset position (see Event.NodePosition), not numbers to read.
        private static string FormatFloat(float value)
            => value switch
            {
                float.MaxValue => "max",
                float.MinValue => "min",
                _ => Invariant.F(value, 3)
            };

        // A detached step half adds its own heights at the diagonal corners; every other surface reads as it always did.
        private string FormatSurface(SectorSurface surface)
            => $"(XnZp={Invariant.I(surface.XnZp)} XpZp={Invariant.I(surface.XpZp)} XpZn={Invariant.I(surface.XpZn)} XnZn={Invariant.I(surface.XnZn)}"
                + $" diagonal={surface.DiagonalSplit} toggled={Format(surface.SplitDirectionToggled)}{FormatStepHalf(surface)})";

        private static string FormatStepHalf(SectorSurface surface)
        {
            if (!surface.StepHalfDetached)
                return string.Empty;

            (int atLowXEnd, int atHighXEnd) = surface.GetStepDiagonal();
            return $" step={Invariant.I(atLowXEnd)}/{Invariant.I(atHighXEnd)}";
        }

        private static string FormatSplit(SectorSplit split)
            => $"(XnZp={Invariant.I(split.XnZp)} XpZp={Invariant.I(split.XpZp)} XpZn={Invariant.I(split.XpZn)} XnZn={Invariant.I(split.XnZn)})";

        private string FormatTexture(Texture? texture)
        {
            if (texture is null)
                return "none";

            if (texture is TextureInvisible)
                return "invisible";

            int index = _level.Settings.Textures.FindIndex(item => ReferenceEquals(item, texture));

            return index >= 0 ? "texture#" + Invariant.I(index) : "<" + texture.GetType().Name + ">";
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

        private string FormatImportedGeometryReference(ImportedGeometry geometry)
        {
            int index = _level.Settings.ImportedGeometries.FindIndex(item => ReferenceEquals(item, geometry));

            return index >= 0 ? "importedGeometry#" + Invariant.I(index) : "<detached ImportedGeometry " + Format(geometry.Info.Name) + ">";
        }

        private string FormatEventSetReference(EventSet eventSet)
        {
            int index = _level.Settings.VolumeEventSets.FindIndex(item => ReferenceEquals(item, eventSet));

            if (index >= 0)
                return "volumeEventSet#" + Invariant.I(index);

            index = _level.Settings.GlobalEventSets.FindIndex(item => ReferenceEquals(item, eventSet));

            return index >= 0 ? "globalEventSet#" + Invariant.I(index) : "<detached " + eventSet.GetType().Name + " " + Format(eventSet.Name) + ">";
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
            => _slots.TryGetValue(room, out int slot) ? Invariant.I(slot) : "?";
    }
}
