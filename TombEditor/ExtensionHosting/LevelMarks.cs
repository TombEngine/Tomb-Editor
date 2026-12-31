#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.Rendering;
using TombEditor.Sessions;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Holds the texts, lines, boxes and colored sectors that the extensions show in the open level, sorted by room, so that a view which draws finds them without a search.
/// </summary>
internal sealed class LevelMarks : IDisposable
{
    // More lines would slow down each frame of the 3D view, and more texts each one of the 2D map.
    private const int MostMarks = 5000;

    private const float LeastWidth = 0.5f;
    private const float GreatestWidth = 50.0f;

    private static readonly Vector4 s_white = Vector4.One;

    private readonly ILevelSessionHost _sessions;
    private readonly LevelIds _ids;
    private readonly ISectorColoring _coloring;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher? _dispatcher;

    // The marks of each extension in the order in which the extensions asked for the service. They are used on the UI thread.
    private readonly List<ExtensionMarks> _extensions = [];
    private Dictionary<(Room Room, int X, int Z), Vector4> _sectors = [];

    /// <summary>Initializes a new instance of the <see cref="LevelMarks"/> class.</summary>
    /// <param name="sessions">Gives the open level.</param>
    /// <param name="ids">Numbers the rooms for the extensions.</param>
    /// <param name="coloring">The colors of the sectors, which the views draw with.</param>
    /// <param name="messenger">Tells when another level was opened, and tells the views of new marks.</param>
    /// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> to work on the thread of the caller.</param>
    public LevelMarks(ILevelSessionHost sessions, LevelIds ids, ISectorColoring coloring, IMessenger messenger, IUiDispatcher? dispatcher = null)
    {
        _sessions = sessions;
        _ids = ids;
        _coloring = coloring;
        _messenger = messenger;
        _dispatcher = dispatcher;

        messenger.Register<LevelMarks, LevelOpenedMessage>(this, static (marks, _) => marks.ClearAll());
        messenger.Register<LevelMarks, RoomListChangedMessage>(this, static (marks, _) => marks.FindObjects());
        messenger.Register<LevelMarks, ObjectChangedMessage>(this, (marks, message) =>
        {
            if (message.ChangeType == ObjectChangeType.Add)
                marks.FindObjects();
            else if (marks.IsAtObjectFromAbove())
                messenger.Send(new LevelMarksChangedMessage());
        });
    }

    /// <summary>Gets the texts of the 3D view by their room; empty while there are none.</summary>
    public Dictionary<Room, List<PlacedLabel>> Labels { get; private set; } = [];

    /// <summary>Gets the lines of the 3D view by their room, the edges of the boxes among them; <see langword="null"/> while there are none.</summary>
    public IReadOnlyDictionary<Room, MarkLine[]>? Lines { get; private set; }

    /// <summary>Gets the texts, lines and boxes of the 2D map by their room; empty while there are none.</summary>
    public IReadOnlyDictionary<Room, FlatMarks> OnMap { get; private set; } = new Dictionary<Room, FlatMarks>();

    /// <summary>Gets the texts, lines and boxes of the 2D grid by their room; empty while there are none.</summary>
    public IReadOnlyDictionary<Room, FlatMarks> OnGrid { get; private set; } = new Dictionary<Room, FlatMarks>();

    /// <summary>Gets the colored sectors by their room, those that lie over others last; empty while there are none.</summary>
    public IReadOnlyDictionary<Room, List<ColoredArea>> Areas { get; private set; } = new Dictionary<Room, List<ColoredArea>>();

    /// <summary>Creates the marks of one extension, of which there are none yet.</summary>
    /// <returns>The marks.</returns>
    public ILevelMarks CreateMarks()
        => new ExtensionMarks(this);

    /// <summary>Stops listening.</summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);

    // On the UI thread, with what an extension has shown last.
    private void Apply(ExtensionMarks marks, NewMarks added)
    {
        if (!_extensions.Contains(marks))
            _extensions.Add(marks);

        Dictionary<RoomId, Room> rooms = added.IsEmpty ? [] : GetRooms();

        if (added.Labels is { } labels)
            marks.Labels = [.. labels.Where(label => rooms.ContainsKey(label.Room)).Select(label => (rooms[label.Room], label))];

        if (added.Lines is { } lines)
            (marks.Shown, marks.Lines) = (lines, Place(lines, rooms));

        if (added.Boxes is { } boxes)
            marks.Boxes = [.. boxes.Where(box => rooms.ContainsKey(box.Room)).Select(box => (rooms[box.Room], box))];

        bool isSeen = (added.Labels is not null || added.Lines is not null || added.Boxes is not null) && UpdateShapes();

        if (added.Sectors is { } sectors)
        {
            marks.Sectors = [.. sectors.Where(mark => rooms.ContainsKey(mark.Room)).Select(mark => (rooms[mark.Room], GetArea(rooms[mark.Room], mark.Area), new Vector4(mark.Color, 1.0f)))];
            isSeen |= UpdateSectors();
        }

        if (isSeen)
            _messenger.Send(new LevelMarksChangedMessage());
    }

    // An object that is deleted, or whose room is, can come back, and another instance can have its id then.
    private void FindObjects()
    {
        if (!_extensions.Exists(static marks => Array.Exists(marks.Shown, IsAtObject)))
            return;

        Dictionary<RoomId, Room> rooms = GetRooms();

        foreach (ExtensionMarks marks in _extensions.Where(static marks => Array.Exists(marks.Shown, IsAtObject)))
            marks.Lines = Place(marks.Shown, rooms);

        if (UpdateShapes())
            _messenger.Send(new LevelMarksChangedMessage());
    }

    private PlacedLine[] Place(LevelLine[] lines, Dictionary<RoomId, Room> rooms)
    {
        HashSet<ObjectId> wanted = [.. lines.SelectMany(static line => new[] { line.FromObject, line.ToObject }).OfType<ObjectId>()];
        Dictionary<ObjectId, ObjectInstance> objects = [];

        if (wanted.Count > 0)
        {
            foreach (ObjectInstance instance in rooms.Values.SelectMany(static room => room.AnyObjects))
            {
                if (_ids.GetId(instance) is var id && wanted.Contains(id))
                    objects.TryAdd(id, instance);
            }
        }

        return [.. lines.Where(line => rooms.ContainsKey(line.Room) && Has(line.FromObject) && Has(line.ToObject)).Select(line => new PlacedLine(rooms[line.Room], line, Get(line.FromObject), Get(line.ToObject)))];

        bool Has(ObjectId? id)
            => id is not { } wantedId || objects.ContainsKey(wantedId);

        ObjectInstance? Get(ObjectId? id)
            => id is { } wantedId ? objects[wantedId] : null;
    }

    // The 3D view draws after each change of an object, and the views from above do not.
    private bool IsAtObjectFromAbove()
        => _extensions.Exists(static marks => marks.Lines.Any(static placed => IsAtObject(placed.Line) && (placed.Line.Views & (LevelMarkViews.Map | LevelMarkViews.Grid)) != 0));

    private static bool IsAtObject(LevelLine line)
        => line.FromObject is not null || line.ToObject is not null;

    private void ClearAll()
    {
        foreach (ExtensionMarks marks in _extensions)
        {
            marks.Labels = [];
            marks.Shown = [];
            marks.Lines = [];
            marks.Boxes = [];
            marks.Sectors = [];
        }

        if (UpdateShapes() | UpdateSectors())
            _messenger.Send(new LevelMarksChangedMessage());
    }

    // Tells whether a view has to draw again.
    private bool UpdateShapes()
    {
        bool hadShapes = HasShapes();

        Labels = _extensions.SelectMany(static marks => marks.Labels)
            .Where(static entry => entry.Label.Views.HasFlag(LevelMarkViews.View3D))
            .GroupBy(static entry => entry.Room, static entry => new PlacedLabel(entry.Label.PositionInRoom, entry.Label.Text, ToColor(entry.Label.Color)))
            .ToDictionary(static room => room.Key, static room => room.ToList());

        Dictionary<Room, MarkLine[]> lines = _extensions.SelectMany(GetLines).GroupBy(static entry => entry.Room, static entry => entry.Line).ToDictionary(static room => room.Key, static room => room.ToArray());

        Lines = lines.Count > 0 ? lines : null;
        OnMap = GetFlat(LevelMarkViews.Map);
        OnGrid = GetFlat(LevelMarkViews.Grid);

        return hadShapes || HasShapes();
    }

    private bool HasShapes()
        => Labels.Count > 0 || Lines is not null || OnMap.Count > 0 || OnGrid.Count > 0;

    private static IEnumerable<(Room Room, MarkLine Line)> GetLines(ExtensionMarks marks)
    {
        foreach (PlacedLine placed in marks.Lines)
        {
            if (placed.Line.Views.HasFlag(LevelMarkViews.View3D))
                yield return (placed.Room, placed.ToMarkLine());
        }

        foreach ((Room room, LevelBox box) in marks.Boxes)
        {
            if (!box.Views.HasFlag(LevelMarkViews.View3D))
                continue;

            Vector4 color = ToColor(box.Color);
            (Vector3 a, Vector3 b) = (box.Corner, box.Opposite);

            // The edges along each axis start at the four corners of the side across it.
            foreach ((bool isFirst, bool isSecond) in new[] { (false, false), (false, true), (true, false), (true, true) })
            {
                float x = isFirst ? b.X : a.X;
                float y = isSecond ? b.Y : a.Y;
                float yOfX = isFirst ? b.Y : a.Y;
                float z = isSecond ? b.Z : a.Z;

                yield return (room, new MarkLine(new Vector3(a.X, yOfX, z), new Vector3(b.X, yOfX, z), color));
                yield return (room, new MarkLine(new Vector3(x, a.Y, z), new Vector3(x, b.Y, z), color));
                yield return (room, new MarkLine(new Vector3(x, y, a.Z), new Vector3(x, y, b.Z), color));
            }
        }
    }

    private Dictionary<Room, FlatMarks> GetFlat(LevelMarkViews view)
    {
        var flat = new Dictionary<Room, FlatMarks>();

        foreach (ExtensionMarks marks in _extensions)
        {
            foreach (PlacedLine placed in marks.Lines.Where(entry => entry.Line.Views.HasFlag(view)))
                Get(placed.Room).Lines.Add(placed);

            foreach ((Room room, LevelBox box) in marks.Boxes.Where(entry => entry.Item2.Views.HasFlag(view)))
                Get(room).Boxes.Add(box);

            foreach ((Room room, LevelLabel label) in marks.Labels.Where(entry => entry.Item2.Views.HasFlag(view)))
                Get(room).Labels.Add(label);
        }

        return flat;

        FlatMarks Get(Room room)
        {
            if (!flat.TryGetValue(room, out FlatMarks? marks))
                flat.Add(room, marks = new FlatMarks());

            return marks;
        }
    }

    private bool UpdateSectors()
    {
        bool hadSectors = _sectors.Count > 0;

        _sectors = [];
        Areas = _extensions.SelectMany(static marks => marks.Sectors).GroupBy(static mark => mark.Room, static mark => new ColoredArea(mark.Area, mark.Color))
            .ToDictionary(static room => room.Key, static room => room.ToList());

        foreach ((Room room, RectangleInt2 area, Vector4 color) in _extensions.SelectMany(static marks => marks.Sectors))
        {
            for (int x = area.X0; x <= area.X1; x++)
            {
                for (int z = area.Y0; z <= area.Y1; z++)
                    _sectors[(room, x, z)] = color;
            }
        }

        _coloring.Info.FindMark = _sectors.Count > 0 ? FindMark : null;

        if (!hadSectors && _sectors.Count == 0)
            return false;

        // The map does not hear this one, which comes many times in an animation of the colors.
        _messenger.Send(new SectorColoringChangedMessage());

        return true;
    }

    private Vector4? FindMark(Room room, int x, int z)
        => _sectors.TryGetValue((room, x, z), out Vector4 color) ? color : null;

    private Dictionary<RoomId, Room> GetRooms()
        => _sessions.Current?.Level.ExistingRooms.ToDictionary(_ids.GetId) ?? [];

    private static Vector4 ToColor(Vector3? color)
        => color is { } given ? new Vector4(given, 1.0f) : s_white;

    private static RectangleInt2 GetArea(Room room, SectorArea area)
    {
        long endX = Math.Min((long)area.X + area.Width, room.NumXSectors) - 1;
        long endZ = Math.Min((long)area.Z + area.Length, room.NumZSectors) - 1;

        return new RectangleInt2(Math.Max(area.X, 0), Math.Max(area.Z, 0), (int)Math.Max(endX, -1), (int)Math.Max(endZ, -1));
    }

    /// <summary>A text in a room.</summary>
    /// <param name="Position">The place in the room.</param>
    /// <param name="Text">The text.</param>
    /// <param name="Color">The color.</param>
    internal readonly record struct PlacedLabel(Vector3 Position, string Text, Vector4 Color);

    /// <summary>A line in a room.</summary>
    /// <param name="Room">The room.</param>
    /// <param name="Line">The line as the extension shows it.</param>
    /// <param name="FromObject">The object at which it begins, or <see langword="null"/>.</param>
    /// <param name="ToObject">The object at which it ends, or <see langword="null"/>.</param>
    internal sealed record PlacedLine(Room Room, LevelLine Line, ObjectInstance? FromObject, ObjectInstance? ToObject)
    {
        /// <summary>Makes the line of the 3D view.</summary>
        /// <returns>The line.</returns>
        public MarkLine ToMarkLine()
            => new(Line.From, Line.To, ToColor(Line.Color)) { FromObject = FromObject, ToObject = ToObject, Style = Line.Style };
    }

    /// <summary>Colored sectors of a room.</summary>
    /// <param name="Area">The sectors, which were all in the room when the extension colored them; the area can be empty.</param>
    /// <param name="Color">The color.</param>
    internal readonly record struct ColoredArea(RectangleInt2 Area, Vector4 Color);

    /// <summary>What a view from above shows in a room.</summary>
    internal sealed class FlatMarks
    {
        /// <summary>Gets the texts.</summary>
        public List<LevelLabel> Labels { get; } = [];

        /// <summary>Gets the lines.</summary>
        public List<PlacedLine> Lines { get; } = [];

        /// <summary>Gets the boxes.</summary>
        public List<LevelBox> Boxes { get; } = [];
    }

    // What an extension has shown and what is not applied yet; null for a kind of mark that did not change.
    private readonly record struct NewMarks(LevelLabel[]? Labels = null, LevelLine[]? Lines = null, LevelBox[]? Boxes = null, SectorMark[]? Sectors = null)
    {
        public bool IsEmpty => Labels is not { Length: > 0 } && Lines is not { Length: > 0 } && Boxes is not { Length: > 0 } && Sectors is not { Length: > 0 };

        public NewMarks Then(NewMarks next)
            => new(next.Labels ?? Labels, next.Lines ?? Lines, next.Boxes ?? Boxes, next.Sectors ?? Sectors);
    }

    // An extension can call from a thread that the UI thread waits for, so no call waits for the UI thread. It comes to the marks when it can, and finds only what was shown last.
    private sealed class ExtensionMarks(LevelMarks owner) : ILevelMarks
    {
        private readonly object _lock = new();

        private NewMarks? _added;

        public IReadOnlyList<(Room Room, LevelLabel Label)> Labels { get; set; } = [];

        // All lines, also those whose object or room is not in the level now.
        public LevelLine[] Shown { get; set; } = [];

        public IReadOnlyList<PlacedLine> Lines { get; set; } = [];

        public IReadOnlyList<(Room Room, LevelBox Box)> Boxes { get; set; } = [];

        public IReadOnlyList<(Room Room, RectangleInt2 Area, Vector4 Color)> Sectors { get; set; } = [];

        public void ShowLabels(IReadOnlyList<LevelLabel> labels)
            => Show(new NewMarks(Labels: [.. Copy(labels, static label => IsPlace(label.PositionInRoom), MostMarks).Where(static label => !string.IsNullOrEmpty(label.Text))]));

        public void ShowLines(IReadOnlyList<LevelLine> lines)
            => Show(new NewMarks(Lines: Copy(lines, static line => IsPlace(line.From) && IsPlace(line.To) && line.Style is null or { Width: >= LeastWidth and <= GreatestWidth }, MostMarks)));

        public void ShowBoxes(IReadOnlyList<LevelBox> boxes)
            => Show(new NewMarks(Boxes: Copy(boxes, static box => IsPlace(box.Corner) && IsPlace(box.Opposite), MostMarks)));

        public void ShowSectors(IReadOnlyList<SectorMark> sectors)
            => Show(new NewMarks(Sectors: Copy(sectors, static _ => true)));

        public void Clear()
            => Show(new NewMarks([], [], [], []));

        // A wrong mark is a fault of the caller, who would not hear of it later on the UI thread.
        private static T[] Copy<T>(IReadOnlyList<T> marks, Func<T, bool> isPlaced, int most = int.MaxValue) where T : class
        {
            T[] copy = [.. marks];

            if (copy.Length > most)
                throw new ArgumentException($"The list has {copy.Length} marks, and {most} are possible.", nameof(marks));

            if (Array.IndexOf(copy, null) >= 0)
                throw new ArgumentException("A mark is missing in the list.", nameof(marks));

            return Array.TrueForAll(copy, mark => isPlaced(mark)) ? copy : throw new ArgumentException("The place of a mark is not a number, or its width is not possible.", nameof(marks));
        }

        private static bool IsPlace(Vector3 position)
            => float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z);

        private void Show(NewMarks marks)
        {
            bool isPosted;

            lock (_lock)
            {
                isPosted = _added is not null;
                _added = _added?.Then(marks) ?? marks;
            }

            if (owner._dispatcher is not { } dispatcher || dispatcher.CheckAccess())
                Apply();
            else if (!isPosted)
                dispatcher.Post(Apply);
        }

        private void Apply()
        {
            NewMarks? added;

            lock (_lock)
                (added, _added) = (_added, null);

            if (added is { } marks)
                owner.Apply(this, marks);
        }
    }
}
