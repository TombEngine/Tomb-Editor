using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Numerics;
using TestSupport;
using TombEditor.Rendering;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;

namespace TombEditor.Core.Tests.Rendering.Emitters;

/// <summary>Draws the rooms of an <see cref="EmitterLevel"/>.</summary>
internal sealed class EmitterView : IDisposable
{
    private readonly Level _level;
    private readonly Room[] _rooms;
    private readonly Size _size;
    private readonly IRhiDevice _device = RenderingTestDevice.CreateDevice();
    private readonly OffscreenSurface _surface;
    private readonly SectorColoringInfo _colors = new(ColorScheme.Default);

    public EmitterView(Level level, int width = 256, int height = 256)
    {
        _level = level;
        _rooms = [.. level.ExistingRooms];
        _size = new Size(width, height);
        Renderer = new LevelRenderer(_device, new WadSceneGeometry());
        _surface = new OffscreenSurface(_device, width, height, antialias: false);

        Vector3 middle = _rooms[0].WorldPos + _rooms[0].GetLocalCenter();
        Camera = new ArcBallCamera(middle, 0.0f, 0.0f, -1.57f, 1.57f, 4 * Level.SectorSizeUnit, 10, 1000000, 0.9f);
    }

    public LevelRenderer Renderer { get; }

    public Camera Camera { get; set; }

    /// <summary>Gets or sets the selected object.</summary>
    public ObjectInstance? Selected { get; set; }

    /// <summary>Draws the rooms without the emitters and without their models, which their effects take the place of.</summary>
    public byte[] DrawRooms(EditorMode mode = EditorMode.FaceEdit)
        => Draw(false, showsMoveables: false, mode: mode);

    public byte[] Draw(bool showsEmitters, TimeSpan? time = null, bool showsMoveables = true, bool hidesHiddenRooms = false, SceneFog? fog = null, EditorMode mode = EditorMode.FaceEdit)
    {
        RenderScene scene = CreateScene(showsEmitters, time, showsMoveables, hidesHiddenRooms, fog, mode);
        return _surface.Draw(new Vector4(0.0f, 0.0f, 0.0f, 1.0f), commands => Renderer.RenderFrame(commands, scene, _rooms));
    }

    /// <summary>Draws a frame without reading it back, and measures only the commands of the renderer.</summary>
    public (TimeSpan Time, long Bytes) Measure(bool showsEmitters, TimeSpan? time)
    {
        RenderScene scene = CreateScene(showsEmitters, time, true, false, null, EditorMode.FaceEdit);
        (TimeSpan, long) cost = default;

        _surface.Draw(default, commands =>
        {
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            long start = Stopwatch.GetTimestamp();
            Renderer.RenderFrame(commands, scene, _rooms);
            cost = (Stopwatch.GetElapsedTime(start), GC.GetAllocatedBytesForCurrentThread() - bytes);
        });

        return cost;
    }

    public void AssertValid()
        => RenderingTestDevice.AssertNoValidationErrors(_device);

    /// <summary>Writes pictures side by side to the folder of the variable TOMBEDITOR_RENDER_DIR, so that they can be looked at; it does nothing without the variable.</summary>
    public void Write(string fileName, params byte[][] pictures)
    {
        string? folder = Environment.GetEnvironmentVariable("TOMBEDITOR_RENDER_DIR");

        if (string.IsNullOrEmpty(folder))
            return;

        int width = _size.Width * pictures.Length;
        var sheet = new byte[width * _size.Height * 4];

        for (int index = 0; index < pictures.Length; index++)
        {
            for (int y = 0; y < _size.Height; y++)
                Array.Copy(pictures[index], y * _size.Width * 4, sheet, ((y * width) + (index * _size.Width)) * 4, _size.Width * 4);
        }

        Directory.CreateDirectory(folder);
        ImageC.FromByteArray(sheet, width, _size.Height).SaveToFile(Path.Combine(folder, fileName));
    }

    /// <summary>Adds up how much brighter the second picture is than the first one, for each color.</summary>
    public static (Vector3 Brighter, Vector3 Darker) Compare(byte[] first, byte[] second)
    {
        Vector3 brighter = default, darker = default;

        for (int offset = 0; offset < first.Length; offset += 4)
        {
            Vector3 change = new Vector3(second[offset + 2] - first[offset + 2], second[offset + 1] - first[offset + 1], second[offset] - first[offset]) / 255.0f;
            brighter += Vector3.Max(change, Vector3.Zero);
            darker += Vector3.Max(-change, Vector3.Zero);
        }

        return (brighter, darker);
    }

    public void Dispose()
    {
        _surface.Dispose();
        Renderer.Dispose();
        _device.Dispose();
    }

    private RenderScene CreateScene(bool showsEmitters, TimeSpan? time, bool showsMoveables, bool hidesHiddenRooms, SceneFog? fog, EditorMode mode)
        => new(_level, Camera, _size, Camera.GetViewProjectionMatrix(_size.Width, _size.Height), _rooms[0],
            SectorRegion.Empty, SectorSelection.None.Bounds, ArrowType.EntireFace, _colors, false, false, false, hidesHiddenRooms, showsMoveables, false, false,
            false, false, false, false, mode, 0.0f, animationTime: time, fog: fog, showParticleEffects: showsEmitters,
            highlighted: Selected is null ? null : HighlightedObjects.Create(Selected));
}
