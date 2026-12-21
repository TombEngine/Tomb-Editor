using System;
using System.Collections.Generic;
using System.Numerics;
using System.Windows.Threading;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Rendering.Preview;
using TombLib.Utils;
using TombLib.Wad;

namespace TombLib.WPF.Controls.Rendering;

/// <summary>Renders browser thumbnails on the same graphics queue as the interactive previews.</summary>
public sealed class OffscreenItemRenderer : IDisposable
{
    private readonly IRhiDevice _device;
    private readonly WadObjectPreviewRenderer _preview;
    private OffscreenSurface? _surface;
    private byte[] _pixels = [];

    public OffscreenItemRenderer() : this(ViewportDevice.Get(Dispatcher.CurrentDispatcher)) { }

    internal OffscreenItemRenderer(IRhiDevice device)
    {
        _device = device;
        _preview = new WadObjectPreviewRenderer(device) { AlphaTest = false };
    }

    private readonly record struct Frame(int Index, Matrix4x4 Projection, WadTexture? Sprite);

    /// <summary>Renders an object or the first sprite of a sequence into an independent image.</summary>
    public ImageC RenderThumbnail(IWadObject wadObject, Vector4 backColor, int size = 128)
        => RenderThumbnails([wadObject], backColor, size)[0];

    /// <summary>Reads mesh and sprite previews together in input order.</summary>
    public ImageC[] RenderThumbnails(IReadOnlyList<IWadObject> items, Vector4 backColor, int size = 128)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        var images = new ImageC[items.Count];
        var frames = new List<Frame>(items.Count);

        for (int i = 0; i < items.Count; i++)
        {
            bool canReclaimSpace = frames.Count > 0 || _preview.HasPackedTextures;
            bool reduced = false;
            var frame = PrepareFrame(items[i], i, size);

            if (_preview.AtlasExhausted)
            {
                // Earlier frames still reference the current atlas and cached geometry.
                if (canReclaimSpace)
                {
                    FlushAndResetAtlas();
                    frame = PrepareFrame(items[i], i, size);
                }

                while (_preview.TryReduceTextureLimit())
                {
                    reduced = true;
                    frame = PrepareFrame(items[i], i, size);
                }
            }

            if (frame is { } ready)
                frames.Add(ready);
            else
                images[i] = ImageC.CreateNew(size, size);

            // Restore full resolution for the next thumbnail.
            if (reduced || _preview.AtlasExhausted)
                FlushAndResetAtlas();
        }

        DrawFrames(items, frames, images, backColor, size);
        return images;

        void FlushAndResetAtlas()
        {
            DrawFrames(items, frames, images, backColor, size);
            frames.Clear();
            _preview.InvalidateAll();
        }
    }

    private Frame? PrepareFrame(IWadObject item, int index, int size)
    {
        if (item is WadSpriteSequence sequence)
        {
            if (sequence.Sprites.Count == 0)
                return null;

            var texture = sequence.Sprites[0].Texture;
            _preview.PrepareSprite(texture);
            return new Frame(index, default, texture);
        }

        var camera = _preview.CreateCamera(item, 50.0f);
        return camera is null ? null : new Frame(index, camera.GetViewProjectionMatrix(size, size), null);
    }

    private void DrawFrames(IReadOnlyList<IWadObject> items, List<Frame> frames, ImageC[] images, Vector4 backColor, int size)
    {
        if (frames.Count == 0)
            return;

        if (frames.Count == 1)
        {
            var image = ImageC.CreateNew(size, size);
            GetSurface(size).Draw(backColor, commands => DrawFrame(commands, 0), image.ToByteArray());
            images[frames[0].Index] = image;
            return;
        }
        int bytes = checked(size * size * 4);
        int total = checked(bytes * frames.Count);

        if (_pixels.Length < total)
            _pixels = new byte[total];

        GetSurface(size).DrawBatch(backColor, frames.Count, DrawFrame, _pixels.AsSpan(0, total));
        for (int i = 0; i < frames.Count; i++)
        {
            var image = ImageC.CreateNew(size, size);
            _pixels.AsSpan(i * bytes, bytes).CopyTo(image.ToByteArray());
            images[frames[i].Index] = image;
        }

        void DrawFrame(ICommandList commands, int index)
        {
            var frame = frames[index];

            if (frame.Sprite is { } sprite)
                _preview.RenderSprite(commands, sprite, size, size, index);
            else
                _preview.Render(commands, items[frame.Index], frame.Projection, index);
        }
    }

    private OffscreenSurface GetSurface(int size)
    {
        if (_surface is null || _surface.Width != size)
        {
            var next = new OffscreenSurface(_device, size, size);
            _surface?.Dispose();
            _surface = next;
        }

        return _surface;
    }

    public void GarbageCollect() => _preview.InvalidateAll();

    public void Dispose()
    {
        _surface?.Dispose();
        _pixels = [];
        _preview.Dispose();
    }
}
