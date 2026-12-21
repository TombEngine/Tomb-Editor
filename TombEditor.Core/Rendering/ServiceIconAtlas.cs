using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using System;
using System.Numerics;
using System.Runtime.InteropServices;
using TombLib.Rendering;
using TombLib.Rendering.Graphics.Rhi;
using TombLib.Utils;

namespace TombEditor.Rendering;

/// <summary>Stores independently filtered marker images in one texture so all distances share a draw call.</summary>
internal sealed class ServiceIconAtlas
{
    private const int IconSize = 89;
    internal const int DisplaySize = (int)(IconSize * 3.5f);
    private const int Gutter = 8;
    private const int Width = 4 * (IconSize + 2 * Gutter);
    private const int Levels = 5;
    private readonly Vector4[,] _regions;
    private readonly ImageC _pixels;
    private readonly int _height;

    public static ServiceIconAtlas Shared { get; } = new();

    private ServiceIconAtlas()
    {
        var icons = Enum.GetValues<ServiceObjectTexture>();
        _regions = new Vector4[icons.Length, Levels];
        Span<int> offsets = stackalloc int[Levels];

        for (int level = 0; level < Levels; level++)
        {
            int cell = SizeAt(level) + 2 * Gutter;
            int columns = Width / cell;
            offsets[level] = _height;
            _height += cell * ((icons.Length + columns - 1) / columns);
        }

        _pixels = ImageC.CreateNew(Width, _height);

        foreach (var icon in icons)
        {
            var image = ViewportTextures.Load(icon);
            using var source = Image.WrapMemory<Bgra32>(image.ToByteArray().AsMemory(), image.Width, image.Height);

            for (int level = 0; level < Levels; level++)
            {
                int size = SizeAt(level);
                int cell = size + 2 * Gutter;
                int columns = Width / cell;
                int x = (int)icon % columns * cell + Gutter;
                int y = offsets[level] + (int)icon / columns * cell + Gutter;
                CopyIcon(source, size, x, y);
                _regions[(int)icon, level] = new Vector4((x + 0.5f) / Width, (y + 0.5f) / _height,
                    (x + size - 0.5f) / Width, (y + size - 0.5f) / _height);
            }
        }
    }

    private static int SizeAt(int level) => level == 0 ? IconSize : IconSize / (level * 2);

    private void CopyIcon(Image<Bgra32> source, int size, int x, int y)
    {
        using var resized = source.Width == size && source.Height == size
            ? null
            : source.Clone(context => context.Resize(size, size, KnownResamplers.Bicubic));
        (resized ?? source).ProcessPixelRows(rows =>
        {
            var atlas = MemoryMarshal.Cast<byte, Bgra32>(_pixels.ToByteArray());

            for (int row = -Gutter; row < size + Gutter; row++)
            {
                var pixels = rows.GetRowSpan(Math.Clamp(row, 0, size - 1));
                var target = atlas.Slice((y + row) * Width + x - Gutter, size + 2 * Gutter);
                target[..Gutter].Fill(pixels[0]);
                pixels.CopyTo(target[Gutter..]);
                target[(Gutter + size)..].Fill(pixels[^1]);
            }
        });
    }

    public TextureHandle Upload(IRhiDevice device)
    {
        return device.CreateTexture(new TextureDesc(TextureKind.Texture2D, Width, _height,
            Format.B8G8R8A8_UNorm, TextureBindFlags.ShaderResource, mipLevels: 1, debugName: "ServiceIconAtlas"), _pixels.ToByteArray());
    }

    public bool HasCoverage(ServiceObjectTexture icon, float distanceInSteps, Vector2 uv, bool bilinear)
    {
        var region = GetRegion(icon, distanceInSteps);
        var texel = new Vector2(
            (region.X + uv.X * (region.Z - region.X)) * Width,
            (region.Y + uv.Y * (region.W - region.Y)) * _height);
        return _pixels.SampleAlpha(texel, bilinear) > 0.0f;
    }

    public Vector4 GetRegion(ServiceObjectTexture icon, float distanceInSteps)
    {
        int level = (int)Math.Clamp(MathF.Round(distanceInSteps), 0.0f, Levels - 1);
        return _regions[(int)icon, level];
    }
}
