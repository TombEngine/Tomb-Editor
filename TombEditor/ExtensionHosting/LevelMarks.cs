#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using TombEditor.Documents;
using TombEditor.Extensions;
using TombEditor.Sessions;
using TombEditor.Viewport;
using TombLib;
using TombLib.LevelData;
using TombLib.Workbench.Threading;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Holds the texts and the colored sectors that the extensions show in the open level, sorted by room, so that a view which draws finds them without a search.
/// </summary>
internal sealed class LevelMarks : IDisposable
{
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
    }

    /// <summary>Gets the texts by their room; empty while there are none.</summary>
    public Dictionary<Room, List<PlacedLabel>> Labels { get; private set; } = [];

    /// <summary>Creates the marks of one extension, of which there are none yet.</summary>
    /// <returns>The marks.</returns>
    public ILevelMarks CreateMarks()
        => new ExtensionMarks(this);

    /// <summary>Stops listening.</summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);

    private void Run(ExtensionMarks marks, Action change)
        => _dispatcher.RunOnUiThread(() =>
        {
            if (!_extensions.Contains(marks))
                _extensions.Add(marks);

            change();
        });

    private void ClearAll()
    {
        foreach (ExtensionMarks marks in _extensions)
        {
            marks.Labels = [];
            marks.Sectors = [];
        }

        UpdateLabels();
        UpdateSectors();
    }

    private void UpdateLabels()
    {
        bool hadLabels = Labels.Count > 0;

        Labels = _extensions.SelectMany(static marks => marks.Labels).GroupBy(static label => label.Room, static label => label.Label).ToDictionary(static room => room.Key, static room => room.ToList());

        if (hadLabels || Labels.Count > 0)
            _messenger.Send(new LevelLabelsChangedMessage());
    }

    private void UpdateSectors()
    {
        bool hadSectors = _sectors.Count > 0;

        _sectors = [];

        foreach ((Room room, RectangleInt2 area, Vector4 color) in _extensions.SelectMany(static marks => marks.Sectors))
        {
            for (int x = area.X0; x <= area.X1; x++)
            {
                for (int z = area.Y0; z <= area.Y1; z++)
                    _sectors[(room, x, z)] = color;
            }
        }

        _coloring.Info.FindMark = _sectors.Count > 0 ? FindMark : null;

        if (hadSectors || _sectors.Count > 0)
            _messenger.Send(new SectorColoringChangedMessage());
    }

    private Vector4? FindMark(Room room, int x, int z)
        => _sectors.TryGetValue((room, x, z), out Vector4 color) ? color : null;

    private Dictionary<RoomId, Room> GetRooms()
        => _sessions.Current?.Level.ExistingRooms.ToDictionary(_ids.GetId) ?? [];

    /// <summary>A text in a room.</summary>
    /// <param name="Position">The place in the room.</param>
    /// <param name="Text">The text.</param>
    /// <param name="Color">The color.</param>
    internal readonly record struct PlacedLabel(Vector3 Position, string Text, Vector4 Color);

    private sealed class ExtensionMarks(LevelMarks owner) : ILevelMarks
    {
        public IReadOnlyList<(Room Room, PlacedLabel Label)> Labels { get; set; } = [];

        public IReadOnlyList<(Room Room, RectangleInt2 Area, Vector4 Color)> Sectors { get; set; } = [];

        public void ShowLabels(IReadOnlyList<LevelLabel> labels)
        {
            LevelLabel[] shown = [.. labels.Where(static label => !string.IsNullOrEmpty(label.Text))];

            owner.Run(this, () =>
            {
                Dictionary<RoomId, Room> rooms = shown.Length > 0 ? owner.GetRooms() : [];

                Labels =
                [
                    .. shown
                        .Where(label => rooms.ContainsKey(label.Room))
                        .Select(label => (rooms[label.Room], new PlacedLabel(label.PositionInRoom, label.Text, label.Color is { } color ? new Vector4(color, 1.0f) : s_white)))
                ];

                owner.UpdateLabels();
            });
        }

        public void ShowSectors(IReadOnlyList<SectorMark> sectors)
        {
            SectorMark[] shown = [.. sectors];

            owner.Run(this, () =>
            {
                Dictionary<RoomId, Room> rooms = shown.Length > 0 ? owner.GetRooms() : [];

                Sectors = [.. shown.Where(mark => rooms.ContainsKey(mark.Room)).Select(mark => (rooms[mark.Room], GetArea(rooms[mark.Room], mark.Area), new Vector4(mark.Color, 1.0f)))];
                owner.UpdateSectors();
            });
        }

        public void Clear()
            => owner.Run(this, () =>
            {
                Labels = [];
                Sectors = [];
                owner.UpdateLabels();
                owner.UpdateSectors();
            });

        private static RectangleInt2 GetArea(Room room, SectorArea area)
        {
            long endX = Math.Min((long)area.X + area.Width, room.NumXSectors) - 1;
            long endZ = Math.Min((long)area.Z + area.Length, room.NumZSectors) - 1;

            return new RectangleInt2(Math.Max(area.X, 0), Math.Max(area.Z, 0), (int)Math.Max(endX, -1), (int)Math.Max(endZ, -1));
        }
    }
}
