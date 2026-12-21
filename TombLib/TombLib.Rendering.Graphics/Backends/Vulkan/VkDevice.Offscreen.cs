using System;
using Silk.NET.Vulkan;
using TombLib.Rendering.Graphics.Rhi;

namespace TombLib.Rendering.Graphics.Backends.Vulkan;

public unsafe sealed partial class VkDevice
{
    internal (RenderPass, Framebuffer, int, int, int) GetOffscreenTarget(in PassDesc pass)
    {
        if (pass.ColorAttachments is not { Length: 1 })
            throw new NotSupportedException("Offscreen rendering requires one color attachment.");

        var color = Textures[pass.ColorAttachments[0].Id];
        var depth = Textures[pass.DepthAttachment.Id];

        if (color.Width != depth.Width || color.Height != depth.Height ||
            color.Samples != depth.Samples || (color.Samples != 1 && color.Samples != SampleCount))
        {
            throw new ArgumentException("Color and depth targets must match in extent and sample count.");
        }

        var views = stackalloc ImageView[3];
        views[0] = color.View;
        views[1] = depth.View;

        if (color.Samples > 1)
        {
            var resolve = Textures[pass.ResolveAttachment.Id];

            if (resolve.Width != color.Width || resolve.Height != color.Height || resolve.Samples != 1 || resolve.Format != color.Format)
                throw new ArgumentException("The resolve target must match the multisampled color target.");

            views[2] = resolve.View;
        }

        var renderPass = GetOrCreateRenderPass(VkMapping.ToVk(color.Format), AttachmentFormat(depth.Format), color.Samples, resolveToSwapchain: false);
        var info = new FramebufferCreateInfo
        {
            SType = StructureType.FramebufferCreateInfo,
            RenderPass = renderPass,
            AttachmentCount = color.Samples > 1 ? 3u : 2u,
            PAttachments = views,
            Width = (uint)color.Width,
            Height = (uint)color.Height,
            Layers = 1
        };
        CheckResult(Api.CreateFramebuffer(Device, in info, null, out var framebuffer), "vkCreateFramebuffer");
        _pendingDeletes.Add(() => Api.DestroyFramebuffer(Device, framebuffer, null));
        return (renderPass, framebuffer, color.Width, color.Height, color.Samples);
    }

    private TransferBuffer _readback;

    public void SubmitAndReadTexture(ICommandList commands, TextureHandle handle, Span<byte> destination)
    {
        if (commands != _activeCmd || !FrameRecording || _activeCmd.AcquiredSwapchain is not null)
            throw new InvalidOperationException("Readback requires the active offscreen command list.");

        var texture = Textures[handle.Id];

        if (texture.Samples != 1 || texture.Aspect != ImageAspectFlags.ColorBit)
            throw new ArgumentException("Readback requires a resolved color target.", nameof(handle));

        int size = checked(texture.Width * texture.Height * TextureUpload.BytesPerPixel(texture.Format));

        if (destination.Length < size)
            throw new ArgumentException("Insufficient memory for the resolved texture.", nameof(destination));

        if (size > _readback.Capacity)
            AllocateTransferBuffer(ref _readback, size, BufferUsageFlags.TransferDstBit);

        _activeCmd.Finish();
        RecordReadback(FrameCmd, texture, 0, _readback, 0);
        CompleteReadback(commands, destination, size);
    }

    public void DrawAndReadFrames(in PassDesc pass, int count, Action<ICommandList, int> draw, Span<byte> destination)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

        if (pass.UseSwapchain)
            throw new ArgumentException("Readback requires an offscreen render target.", nameof(pass));

        var texture = Textures[(pass.ResolveAttachment.IsValid ? pass.ResolveAttachment : pass.ColorAttachments[0]).Id];
        int stride = checked(texture.Width * texture.Height * TextureUpload.BytesPerPixel(texture.Format));
        int size = checked(stride * count);

        if (destination.Length < size)
            throw new ArgumentException("Insufficient memory for the frame batch.", nameof(destination));

        var commands = BeginCommandList();

        if (size > _readback.Capacity)
            AllocateTransferBuffer(ref _readback, size, BufferUsageFlags.TransferDstBit);

        for (int i = 0; i < count; i++)
        {
            if (!commands.TryBeginPass(pass))
                throw new InvalidOperationException("The offscreen render target is unavailable.");

            draw(commands, i);

            if (commands != _activeCmd || !FrameRecording)
                throw new InvalidOperationException("The offscreen batch was interrupted.");

            commands.EndPass();
            RecordReadback(FrameCmd, texture, 0, _readback, i * stride);
        }

        CompleteReadback(commands, destination, size);
    }

    public void ReadTextureLayer(TextureHandle handle, int layer, Span<byte> destination)
    {
        var texture = Textures[handle.Id];
        ArgumentOutOfRangeException.ThrowIfNegative(layer);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(layer, texture.ArrayLayers);

        if (texture.Samples != 1 || texture.Aspect != ImageAspectFlags.ColorBit ||
            texture.CurrentLayout != ImageLayout.ShaderReadOnlyOptimal)
            throw new ArgumentException("Expected an uploaded single-sample color texture.", nameof(handle));

        int size = checked(texture.Width * texture.Height * TextureUpload.BytesPerPixel(texture.Format));

        if (destination.Length < size)
            throw new ArgumentException("Insufficient space for the texture layer.", nameof(destination));

        // Keep large diagnostic copies out of the persistent thumbnail readback buffer.
        TransferBuffer temporary = default;
        AllocateTransferBuffer(ref temporary, size, BufferUsageFlags.TransferDstBit);

        try
        {
            RecordReadback(BeginUploads(), texture, layer, temporary, 0);
            FlushUploads();
            new ReadOnlySpan<byte>(temporary.Data, size).CopyTo(destination);
        }
        finally
        {
            ReleaseTransferBuffer(ref temporary);
        }
    }

    private void RecordReadback(CommandBuffer commands, VkTextureRes texture, int layer, in TransferBuffer target, int offset)
    {
        var previousLayout = texture.CurrentLayout;
        TransitionImage(commands, texture, ImageLayout.TransferSrcOptimal);
        var region = new BufferImageCopy
        {
            BufferOffset = (ulong)offset,
            ImageSubresource = new ImageSubresourceLayers { AspectMask = texture.Aspect, BaseArrayLayer = (uint)layer, LayerCount = 1 },
            ImageExtent = new Extent3D((uint)texture.Width, (uint)texture.Height, 1)
        };
        Api.CmdCopyImageToBuffer(commands, texture.Image, ImageLayout.TransferSrcOptimal, target.Buffer, 1, in region);
        TransitionImage(commands, texture, previousLayout);
    }

    private void CompleteReadback(ICommandList commands, Span<byte> destination, int size)
    {
        Submit(commands);
        WaitForFrame();
        new ReadOnlySpan<byte>(_readback.Data, size).CopyTo(destination);
    }
}
