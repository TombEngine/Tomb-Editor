using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Wad;

namespace TombEditor.Rendering.DirectionMarks;

/// <summary>
/// Draws how doors and trapdoors open and where balls roll to. The marks of a room go to the graphics card once and again only after one of its objects or the space around them has changed; a frame without a
/// change only compares where the objects are.
/// </summary>
internal sealed class DirectionMarkRenderer : IDisposable
{
    // The parts of the marks; the number of a part is the instance that has its color.
    private const int Edge = 0;
    private const int Inside = 1;
    private const int PartCount = 2;

    // The edge of the trigger links: dark round a light color and light round a dark one.
    private const float EdgeOpacity = 0.35f;
    private const float DarkestWithDarkEdge = 0.28f;

    private readonly IRhiDevice _device;
    private readonly WadSceneGeometry _geometry;
    private readonly PipelineHandle _pipeline;
    private readonly BufferHandle _view;
    private readonly BufferHandle _colors;

    private readonly BufferHandle[] _constants = new BufferHandle[1];
    private readonly VertexBufferBinding[] _vertexBuffers = new VertexBufferBinding[2];
    private readonly Dictionary<Room, RoomMarks> _rooms = [];
    private OpeningMoveables? _openings;

    /// <summary>Initializes a new instance of the <see cref="DirectionMarkRenderer"/> class.</summary>
    /// <param name="device">The device.</param>
    /// <param name="geometry">The poses of the models and the way that they open.</param>
    public DirectionMarkRenderer(IRhiDevice device, WadSceneGeometry geometry)
    {
        _device = device;
        _geometry = geometry;

        (ShaderBytecode vertexShader, ShaderBytecode fragmentShader) = ShaderLibrary.Load("Gizmo");

        // The marks lie close to a floor or a leaf, so they are taken a little toward the camera.
        _pipeline = device.CreatePipeline(new PipelineDesc
        {
            VertexShader = vertexShader,
            FragmentShader = fragmentShader,
            VertexAttributes = new[]
            {
                new VertexAttribute("POSITION", 0, Format.R32G32B32_Float, bufferSlot: 0, offset: 0),
                new VertexAttribute("COLOR", 0, Format.R8G8B8A8_UNorm, bufferSlot: 1, offset: 0, perInstance: true)
            },
            VertexBufferLayouts = new[] { new VertexBufferLayout(strideBytes: Unsafe.SizeOf<Vector3>()), new VertexBufferLayout(strideBytes: sizeof(uint), perInstance: true) },
            Topology = PrimitiveTopology.TriangleList,
            Rasterizer = new RasterizerState(CullMode.None, depthBias: -4, slopeBias: -1.0f),
            DepthStencil = DepthStencilState.DepthReadOnly,
            BlendStates = new[] { BlendState.AlphaBlend },
            ColorAttachmentFormats = new[] { Format.B8G8R8A8_UNorm },
            DepthAttachmentFormat = Format.D24_UNorm_S8_UInt,
            DebugName = "DirectionMarkPipeline"
        });

        _view = device.CreateBuffer(new BufferDesc(Unsafe.SizeOf<ViewParams>(), BufferUsage.DynamicUniform, BufferBindFlags.Constant, debugName: "DirectionMarkViewParams"), []);
        _colors = device.CreateBuffer(new BufferDesc(PartCount * sizeof(uint), BufferUsage.DynamicVertex, BufferBindFlags.Vertex, debugName: "DirectionMarkColors"), []);
    }

    /// <summary>Draws the marks of the rooms that are drawn, but not of a hidden room that is drawn faded.</summary>
    /// <param name="commands">The commands of the frame.</param>
    /// <param name="scene">The scene.</param>
    /// <param name="visibleRooms">The rooms that are drawn.</param>
    public void Render(ICommandList commands, in RenderScene scene, ReadOnlySpan<Room> visibleRooms)
    {
        if (!scene.ShowDirectionMarks || scene.Level is not { } level)
            return;

        OpeningMoveables openings = level.Settings.Engine.Objects.OpeningMoveables;

        // Another engine opens other objects.
        if (!ReferenceEquals(openings, _openings))
            Forget();

        _openings = openings;
        bool isBound = false;

        foreach (Room room in visibleRooms)
        {
            if (scene.HideHiddenRooms && room.Properties.Hidden)
                continue;

            if (Update(room, openings) is not { Vertices.IsValid: true } marks)
                continue;

            if (!isBound)
                Bind(commands, scene);

            isBound = true;
            _vertexBuffers[0] = new VertexBufferBinding(marks.Vertices, 0);
            _vertexBuffers[1] = new VertexBufferBinding(_colors, 0);
            commands.SetVertexBuffers(_vertexBuffers);
            commands.Draw(marks.EdgeCount, instanceCount: 1, firstVertex: 0, Edge);
            commands.Draw(marks.InsideCount, instanceCount: 1, marks.EdgeCount, Inside);
        }
    }

    /// <summary>
    /// Has to be called after a change of a floor, a ceiling, a wall or a portal. An object can stand before the room that was changed, so this is not only about the objects of that room. The next
    /// frame makes the marks again that lie on a floor. The others are made again only when a place beside their object was open space and is no more, or the other way round.
    /// </summary>
    public void InvalidateSpace()
    {
        foreach (RoomMarks marks in _rooms.Values)
            marks.IsStale |= marks.HasBalls || marks.AskedPlaces.Count > 0;
    }

    /// <summary>Has to be called after a moveable came, went or changed. A bridge, a trapdoor or a block leads a ball that lies on it or beside it, in whichever room it is.</summary>
    /// <param name="moveable">The moveable.</param>
    public void InvalidateMoveable(MoveableInstance moveable)
    {
        if (_openings?.FloorObjects.Contains(moveable.WadObjectId.TypeId) != true && !_rooms.Values.Any(marks => marks.FloorObjects.Contains(moveable)))
            return;

        foreach (RoomMarks marks in _rooms.Values)
            marks.IsStale |= marks.HasBalls;
    }

    /// <summary>Lets go of all marks. The next frame makes them again.</summary>
    public void Forget()
    {
        foreach (RoomMarks marks in _rooms.Values)
            DropVertices(marks);

        _rooms.Clear();
    }

    public void Dispose()
    {
        Forget();
        _device.Destroy(_view);
        _device.Destroy(_colors);
        _device.Destroy(_pipeline);
    }

    /// <summary>Gets the color of the edges and of the insides of the marks.</summary>
    /// <param name="scheme">The colors of the view.</param>
    /// <returns>The colors.</returns>
    internal static (uint Edge, uint Inside) GetColors(ColorScheme scheme)
    {
        Vector4 color = scheme.ColorDirectionMark;
        var edge = new Vector4(new Vector3(new Vector3(color.X, color.Y, color.Z).GetLuma() < DarkestWithDarkEdge ? 1.0f : 0.0f), color.W * EdgeOpacity);

        return (EditorGeometryRenderer.PackRgba(edge), EditorGeometryRenderer.PackRgba(color));
    }

    private void Bind(ICommandList commands, in RenderScene scene)
    {
        var view = new ViewParams { ViewProjection = scene.ViewProjection };
        Span<uint> colors = stackalloc uint[PartCount];
        (colors[Edge], colors[Inside]) = GetColors(scene.ColoringInfo.SectorColorScheme);

        commands.UpdateBuffer(_view, 0, MemoryMarshal.AsBytes(new ReadOnlySpan<ViewParams>(in view)));
        commands.UpdateBuffer(_colors, 0, MemoryMarshal.AsBytes(colors));
        commands.SetPipeline(_pipeline);
        _constants[0] = _view;
        commands.SetBindings(new Bindings { ConstantBuffers = _constants });
    }

    // Gets the marks of a room, made again when an object that has them came, went or changed.
    private RoomMarks? Update(Room room, OpeningMoveables openings)
    {
        _rooms.TryGetValue(room, out RoomMarks? marks);
        int count = 0;
        bool isCurrent = marks is not { IsStale: true } || IsStillRight(room, marks);

        for (int i = 0; i < room.Objects.Count && isCurrent; i++)
        {
            if (room.Objects[i] is not MoveableInstance moveable || !openings.Contains(moveable.WadObjectId.TypeId))
                continue;

            isCurrent = marks is not null && count < marks.Objects.Count && marks.Objects[count] == MarkedObject.Of(moveable);
            count++;
        }

        if (isCurrent && count == (marks?.Objects.Count ?? 0))
            return marks;

        if (marks is not null)
            DropVertices(marks);

        marks = Create(room, openings);
        _rooms[room] = marks;

        return marks;
    }

    private static bool IsStillRight(Room room, RoomMarks marks)
    {
        if (marks.HasBalls)
            return false;

        var space = new RoomSpace(room);

        if (marks.AskedPlaces.Any(place => space.IsOpen(place.Position) != place.IsOpen))
            return false;

        marks.IsStale = false;
        return true;
    }

    private RoomMarks Create(Room room, OpeningMoveables openings)
    {
        var builder = new DirectionMarkBuilder(_geometry, room);
        var marks = new RoomMarks();

        foreach (PositionBasedObjectInstance instance in room.Objects)
        {
            if (instance is not MoveableInstance moveable || !openings.Contains(moveable.WadObjectId.TypeId))
                continue;

            marks.Objects.Add(MarkedObject.Of(moveable));
            marks.HasBalls |= openings.IsBall(moveable.WadObjectId.TypeId);
            builder.Add(moveable);
        }

        marks.AskedPlaces = builder.AskedPlaces;
        marks.FloorObjects = builder.FloorObjects.Select(static found => found.Instance).ToHashSet();
        MarkTriangles triangles = builder.Triangles;
        Vector3[] vertices = [.. triangles.Edges, .. triangles.Insides];

        if (vertices.Length > 0)
        {
            ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes<Vector3>(vertices);
            marks.Vertices = _device.CreateBuffer(new BufferDesc(bytes.Length, BufferUsage.Immutable, BufferBindFlags.Vertex, debugName: "DirectionMarkVertices"), bytes);
            marks.EdgeCount = triangles.Edges.Count;
            marks.InsideCount = triangles.Insides.Count;
        }

        return marks;
    }

    private void DropVertices(RoomMarks marks)
    {
        if (marks.Vertices.IsValid)
            _device.Destroy(marks.Vertices);

        marks.Vertices = default;
    }

    // What the marks of an object depend on, apart from the wads and the space around it, which tell when they change.
    private readonly record struct MarkedObject(MoveableInstance Instance, WadMoveableId Id, Vector3 Position, float RotationY, float RotationX, float Roll, short Ocb)
    {
        public static MarkedObject Of(MoveableInstance moveable)
            => new(moveable, moveable.WadObjectId, moveable.WorldPosition, moveable.RotationY, moveable.RotationX, moveable.Roll, moveable.Ocb);
    }

    private sealed class RoomMarks
    {
        public List<MarkedObject> Objects { get; } = [];

        public BufferHandle Vertices { get; set; }

        public int EdgeCount { get; set; }

        public int InsideCount { get; set; }

        public bool HasBalls { get; set; }

        public IReadOnlyList<AskedPlace> AskedPlaces { get; set; } = [];

        // They were near when the marks were made. One that has become another object since is known by this alone.
        public IReadOnlySet<MoveableInstance> FloorObjects { get; set; } = FrozenSet<MoveableInstance>.Empty;

        public bool IsStale { get; set; }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 256)]
    private struct ViewParams
    {
        public Matrix4x4 ViewProjection;
    }
}
