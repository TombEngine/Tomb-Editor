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

    /// <summary>Renders an object or the first sprite of a sequence into an independent image.</summary>
    public ImageC RenderThumbnail(IWadObject wadObject, Vector4 backColor, int size = 128)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        var image = ImageC.CreateNew(size, size);

        if (wadObject is WadSpriteSequence sequence)
        {
            if (sequence.Sprites.Count > 0)
            {
                var texture = sequence.Sprites[0].Texture;
                GetSurface(size).Draw(backColor, commands => _preview.RenderSprite(commands, texture, size, size), image.ToByteArray());
            }
        }
        else if (_preview.CreateCamera(wadObject, 50.0f) is { } camera)
        {
            var viewProjection = camera.GetViewProjectionMatrix(size, size);
            GetSurface(size).Draw(backColor, commands => _preview.Render(commands, wadObject, viewProjection), image.ToByteArray());
        }

        return image;
    }

    /// <summary>Reads a batch of mesh previews in one transfer. Sprite previews use their own shader.</summary>
    public ImageC[] RenderThumbnails(IReadOnlyList<IWadObject> items, Vector4 backColor, int size = 128)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        var images = new ImageC[items.Count];

        if (items.Count == 0)
            return images;

        var meshes = new List<(int Index, Matrix4x4 Projection)>(items.Count);

        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] is WadSpriteSequence)
                images[i] = RenderThumbnail(items[i], backColor, size);
            else if (_preview.CreateCamera(items[i], 50.0f) is { } camera)
                meshes.Add((i, camera.GetViewProjectionMatrix(size, size)));
            else
                images[i] = ImageC.CreateNew(size, size);
        }

        if (meshes.Count == 0)
            return images;

        int bytes = checked(size * size * 4);
        int total = checked(bytes * meshes.Count);

        if (_pixels.Length < total)
            _pixels = new byte[total];

        GetSurface(size).DrawBatch(backColor, meshes.Count, (commands, index) =>
        {
            var mesh = meshes[index];
            _preview.Render(commands, items[mesh.Index], mesh.Projection, index);
        }, _pixels.AsSpan(0, total));

        for (int i = 0; i < meshes.Count; i++)
        {
            var image = ImageC.CreateNew(size, size);
            _pixels.AsSpan(i * bytes, bytes).CopyTo(image.ToByteArray());
            images[meshes[i].Index] = image;
        }

        return images;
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
