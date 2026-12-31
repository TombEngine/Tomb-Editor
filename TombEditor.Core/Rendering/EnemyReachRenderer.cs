using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using TombEditor.Pathfinding;
using TombLib;
using TombLib.LevelData;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;

namespace TombEditor.Rendering;

/// <summary>
/// Tints the floor that the selected enemy can get to, with a line round it; the sectors with the Box flag have a color of their own and stripes. The triangles go to the graphics card once for each
/// new floor. Their colors are apart, one for each part, so an outdated picture and another color scheme need no new triangles.
/// </summary>
internal sealed class EnemyReachRenderer : IDisposable
{
    // The parts of the floor of a room; the number of a part is the instance that has its color.
    private const int Ground = 0;
    private const int BoxGround = 1;
    private const int BoxStripes = 2;
    private const int Outline = 3;
    private const int PartCount = 4;

    private const float GroundOpacity = 0.4f;
    private const float OutdatedGroundOpacity = 0.2f;
    private const float OutdatedLineOpacity = 0.5f;

    private readonly IRhiDevice _device;
    private readonly PipelineHandle _pipeline;
    private readonly BufferHandle _view;
    private readonly BufferHandle _colors;

    private readonly BufferHandle[] _constants = new BufferHandle[1];
    private readonly VertexBufferBinding[] _vertexBuffers = new VertexBufferBinding[2];

    private readonly Dictionary<Room, EnemyReachRoom> _rooms = [];
    private EnemyReachFloor _floor = EnemyReachFloor.Empty;
    private BufferHandle _vertices;

    /// <summary>Initializes a new instance of the <see cref="EnemyReachRenderer"/> class.</summary>
    /// <param name="device">The device.</param>
    public EnemyReachRenderer(IRhiDevice device)
    {
        _device = device;

        (ShaderBytecode vertexShader, ShaderBytecode fragmentShader) = ShaderLibrary.Load("Gizmo");

        // The triangles lie on those of the rooms, so they are taken a little toward the camera.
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
            DebugName = "EnemyReachPipeline"
        });

        _view = device.CreateBuffer(new BufferDesc(Unsafe.SizeOf<ViewParams>(), BufferUsage.DynamicUniform, BufferBindFlags.Constant, debugName: "EnemyReachViewParams"), []);
        _colors = device.CreateBuffer(new BufferDesc(PartCount * sizeof(uint), BufferUsage.DynamicVertex, BufferBindFlags.Vertex, debugName: "EnemyReachColors"), []);
    }

    /// <summary>Draws the floor in the rooms that are drawn, but not in a room that was moved or resized since, nor in a hidden room that is drawn faded.</summary>
    /// <param name="commands">The commands of the frame.</param>
    /// <param name="scene">The scene, with the picture and the colors.</param>
    /// <param name="visibleRooms">The rooms that are drawn.</param>
    public void Render(ICommandList commands, in RenderScene scene, ReadOnlySpan<Room> visibleRooms)
    {
        EnemyReachPicture picture = scene.EnemyReach ?? EnemyReachPicture.Off;

        if (!ReferenceEquals(picture.Floor, _floor))
            Take(picture.Floor);

        if (_rooms.Count == 0)
            return;

        var view = new ViewParams { ViewProjection = scene.ViewProjection };
        ReadOnlySpan<uint> colors = GetColors(scene.ColoringInfo.SectorColorScheme, picture.IsOutdated);

        commands.UpdateBuffer(_view, 0, MemoryMarshal.AsBytes(new ReadOnlySpan<ViewParams>(in view)));
        commands.UpdateBuffer(_colors, 0, MemoryMarshal.AsBytes(colors));
        commands.SetPipeline(_pipeline);
        _constants[0] = _view;
        commands.SetBindings(new Bindings { ConstantBuffers = _constants });
        _vertexBuffers[0] = new VertexBufferBinding(_vertices, 0);
        _vertexBuffers[1] = new VertexBufferBinding(_colors, 0);
        commands.SetVertexBuffers(_vertexBuffers);

        foreach (Room room in visibleRooms)
        {
            if (!_rooms.TryGetValue(room, out EnemyReachRoom? floor) || !floor.IsInPlace || scene.HideHiddenRooms && room.Properties.Hidden)
                continue;

            Draw(commands, floor.Ground, Ground);
            Draw(commands, floor.BoxGround, BoxGround);
            Draw(commands, floor.BoxStripes, BoxStripes);
            Draw(commands, floor.Outline, Outline);
        }
    }

    /// <summary>Lets go of the floor and its level. The next frame takes the floor of its picture again.</summary>
    public void Forget()
    {
        DropVertices();
        _floor = EnemyReachFloor.Empty;
    }

    public void Dispose()
    {
        DropVertices();
        _device.Destroy(_view);
        _device.Destroy(_colors);
        _device.Destroy(_pipeline);
    }

    /// <summary>Gets the colors of the parts: the ground lets the floor through, the lines hardly do, and an outdated picture is gray and faint.</summary>
    /// <param name="scheme">The colors of the view.</param>
    /// <param name="isOutdated">Whether the picture is outdated.</param>
    /// <returns>The color of each part.</returns>
    internal static uint[] GetColors(ColorScheme scheme, bool isOutdated)
    {
        var colors = new uint[PartCount];

        colors[Ground] = Pack(scheme.ColorEnemyReach, isOutdated ? OutdatedGroundOpacity : GroundOpacity, isOutdated);
        colors[BoxGround] = Pack(scheme.ColorEnemyReachBox, isOutdated ? OutdatedGroundOpacity : GroundOpacity, isOutdated);
        colors[BoxStripes] = Pack(scheme.ColorEnemyReachBox, isOutdated ? OutdatedLineOpacity : 1.0f, isOutdated);
        colors[Outline] = Pack(scheme.ColorEnemyReach, isOutdated ? OutdatedLineOpacity : 1.0f, isOutdated);
        return colors;
    }

    private static uint Pack(Vector4 color, float opacity, bool isGray)
    {
        var tone = new Vector3(color.X, color.Y, color.Z);

        if (isGray)
            tone = new Vector3(tone.GetLuma());

        return EditorGeometryRenderer.PackRgba(new Vector4(tone, color.W * opacity));
    }

    private static void Draw(ICommandList commands, VertexRange part, int color)
    {
        if (part.Count > 0)
            commands.Draw(part.Count, instanceCount: 1, part.First, color);
    }

    private void Take(EnemyReachFloor floor)
    {
        DropVertices();
        _floor = floor;

        if (floor.Vertices.IsEmpty)
            return;

        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(floor.Vertices.Span);
        _vertices = _device.CreateBuffer(new BufferDesc(bytes.Length, BufferUsage.Immutable, BufferBindFlags.Vertex, debugName: "EnemyReachVertices"), bytes);

        foreach (EnemyReachRoom room in floor.Rooms)
            _rooms.Add(room.Room, room);
    }

    private void DropVertices()
    {
        _rooms.Clear();

        if (_vertices.IsValid)
            _device.Destroy(_vertices);

        _vertices = default;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1, Size = 256)]
    private struct ViewParams
    {
        public Matrix4x4 ViewProjection;
    }
}
