using System;
using System.Numerics;

namespace TombLib.Rendering.Graphics.Rhi;

/// <summary>Owns one viewport on a shared device. The native window must outlive the surface.</summary>
public sealed class RenderSurface : IDisposable
{
    private readonly IRhiDevice _device;
    private readonly PassDesc _pass;
    private bool _disposed;

    public int Width { get; private set; }
    public int Height { get; private set; }

    public RenderSurface(IRhiDevice device, in SwapchainDesc description)
    {
        _device = device;
        Width = description.Width;
        Height = description.Height;
        _pass = new PassDesc
        {
            UseSwapchain = true,
            Swapchain = device.CreateSwapchain(description),
            ColorLoadOps = [LoadOp.Clear],
            ColorStoreOps = [StoreOp.Store],
            ClearColors = [Vector4.Zero],
            DepthLoadOp = LoadOp.Clear,
            DepthStoreOp = StoreOp.DontCare,
            ClearDepth = 1.0f
        };
    }

    public void Resize(int width, int height)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (Width == width && Height == height)
            return;

        // A minimized viewport has no drawable area. Keep the existing attachments until it returns.
        if (width > 0 && height > 0)
            _device.ResizeSwapchain(_pass.Swapchain, width, height);

        Width = width;
        Height = height;
    }

    /// <summary>Returns true if a frame was presented to the native surface.</summary>
    public bool Draw(Vector4 clearColor, Action<ICommandList> draw)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (Width <= 0 || Height <= 0)
            return false;

        _pass.ClearColors[0] = clearColor;
        ICommandList commands = _device.BeginCommandList();

        if (!commands.TryBeginPass(_pass))
        {
            _device.Submit(commands);
            return false;
        }

        draw(commands);
        commands.EndPass();
        _device.Submit(commands);
        return _device.Present(_pass.Swapchain);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _device.Destroy(_pass.Swapchain);
    }
}
