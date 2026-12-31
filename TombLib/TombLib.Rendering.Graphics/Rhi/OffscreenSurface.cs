using System;
using System.Numerics;

namespace TombLib.Rendering.Graphics.Rhi;

/// <summary>A reusable render target with tightly packed BGRA readback for thumbnails.</summary>
public sealed class OffscreenSurface : IDisposable
{
    private readonly IRhiDevice _device;
    private readonly PassDesc _pass;
    private bool _disposed;

    public int Width { get; }
    public int Height { get; }

    public OffscreenSurface(IRhiDevice device, int width, int height, bool antialias = true)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        _device = device;
        Width = width;
        Height = height;
        int samples = antialias ? device.SampleCount : 1;
        var pass = new PassDesc
        {
            ViewportWidth = width,
            ViewportHeight = height,
            ColorAttachments = new TextureHandle[1],
            ColorLoadOps = [LoadOp.Clear],
            ColorStoreOps = [StoreOp.Store],
            ClearColors = [Vector4.Zero],
            DepthLoadOp = LoadOp.Clear,
            DepthStoreOp = StoreOp.DontCare,
            ClearDepth = 1.0f
        };

        try
        {
            pass.ColorAttachments[0] = CreateColor(samples);
            pass.DepthAttachment = device.CreateTexture(new TextureDesc(TextureKind.Texture2D, width, height,
                Format.D24_UNorm_S8_UInt, TextureBindFlags.DepthStencil, samples: samples), []);

            if (samples > 1)
                pass.ResolveAttachment = CreateColor(1);

            _pass = pass;
        }
        catch
        {
            Release(pass);
            throw;
        }
    }

    private TextureHandle CreateColor(int samples)
    {
        var desc = new TextureDesc(TextureKind.Texture2D, Width, Height, Format.B8G8R8A8_UNorm, TextureBindFlags.RenderTarget, samples: samples);
        return _device.CreateTexture(desc, []);
    }

    public byte[] Draw(Vector4 clearColor, Action<ICommandList> draw)
    {
        var pixels = new byte[checked(Width * Height * 4)];
        Draw(clearColor, draw, pixels);
        return pixels;
    }

    public void Draw(Vector4 clearColor, Action<ICommandList> draw, Span<byte> destination)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentOutOfRangeException.ThrowIfLessThan(destination.Length, checked(Width * Height * 4));

        _pass.ClearColors[0] = clearColor;
        var commands = _device.BeginCommandList();

        if (!commands.TryBeginPass(_pass))
            throw new InvalidOperationException("The offscreen render target is unavailable.");

        draw(commands);
        commands.EndPass();
        var target = _pass.ResolveAttachment.IsValid ? _pass.ResolveAttachment : _pass.ColorAttachments[0];
        _device.SubmitAndReadTexture(commands, target, destination);
    }

    /// <summary>Draws independent frames. Each draw must keep its buffers valid until submission.</summary>
    public void DrawBatch(Vector4 clearColor, int count, Action<ICommandList, int> draw, Span<byte> destination)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        ArgumentOutOfRangeException.ThrowIfLessThan(destination.Length, checked(Width * Height * 4 * count));

        _pass.ClearColors[0] = clearColor;
        _device.DrawAndReadFrames(_pass, count, draw, destination);
    }

    private void Release(in PassDesc pass)
    {
        if (pass.ResolveAttachment.IsValid)
            _device.Destroy(pass.ResolveAttachment);

        if (pass.DepthAttachment.IsValid)
            _device.Destroy(pass.DepthAttachment);

        if (pass.ColorAttachments[0].IsValid)
            _device.Destroy(pass.ColorAttachments[0]);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        Release(_pass);
    }
}
