using Silk.NET.Vulkan;
using System;
using TombLib.Rendering.Graphics.Rhi;

namespace TombLib.Rendering.Graphics.Backends.Vulkan;

public unsafe sealed partial class VkDevice
{
    // One upload stream precedes the frame on the same queue. It survives an
    // abandoned draw because cached meshes still depend on the recorded copies.
    private CommandBuffer _uploadCommands;
    private bool _recordingUploads;
    private TransferBuffer _upload;
    private int _uploadOffset;

    public void ClearTexture(TextureHandle handle, int firstLayer = 0)
    {
        var texture = Textures[handle.Id];
        ArgumentOutOfRangeException.ThrowIfNegative(firstLayer);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(firstLayer, texture.ArrayLayers);

        if (texture.Aspect != ImageAspectFlags.ColorBit || (texture.BindFlags & TextureBindFlags.ShaderResource) == 0)
            throw new ArgumentException("Expected a sampled color texture.", nameof(handle));

        var commands = BeginUploads();
        TransitionImage(commands, texture, ImageLayout.TransferDstOptimal);
        var range = new ImageSubresourceRange(texture.Aspect, 0, (uint)texture.MipLevels,
            (uint)firstLayer, (uint)(texture.ArrayLayers - firstLayer));
        ClearColorValue black = default;
        Api.CmdClearColorImage(commands, texture.Image, ImageLayout.TransferDstOptimal, in black, 1, in range);
        TransitionImage(commands, texture, ImageLayout.ShaderReadOnlyOptimal);
    }

    public void CopyTextureLayers(TextureHandle source, TextureHandle destination)
    {
        var from = Textures[source.Id];
        var to = Textures[destination.Id];

        if (source.Id == destination.Id || from.Width != to.Width || from.Height != to.Height ||
            from.Format != to.Format || from.ArrayLayers > to.ArrayLayers || from.Aspect != ImageAspectFlags.ColorBit ||
            from.Samples != 1 || to.Samples != 1 || from.MipLevels != 1 || to.MipLevels != 1 ||
            (from.BindFlags & TextureBindFlags.ShaderResource) == 0 || (to.BindFlags & TextureBindFlags.ShaderResource) == 0)
            throw new ArgumentException("Expected distinct compatible single-mip sampled color textures.");

        if (from.CurrentLayout == ImageLayout.Undefined)
            throw new InvalidOperationException("The source texture has not been initialized.");

        var commands = BeginUploads();
        TransitionImage(commands, from, ImageLayout.TransferSrcOptimal);
        TransitionImage(commands, to, ImageLayout.TransferDstOptimal);
        var layers = new ImageSubresourceLayers(from.Aspect, 0, 0, (uint)from.ArrayLayers);
        var region = new ImageCopy
        {
            SrcSubresource = layers,
            DstSubresource = layers,
            Extent = new Extent3D((uint)from.Width, (uint)from.Height, 1)
        };
        Api.CmdCopyImage(commands, from.Image, ImageLayout.TransferSrcOptimal, to.Image, ImageLayout.TransferDstOptimal, 1, in region);
        TransitionImage(commands, from, ImageLayout.ShaderReadOnlyOptimal);
        TransitionImage(commands, to, ImageLayout.ShaderReadOnlyOptimal);
    }

    private CommandBuffer BeginUploads()
    {
        if (_recordingUploads)
            return _uploadCommands;

        WaitForFrame();

        if (!FrameRecording)
            FlushPendingDeletes();

        CheckResult(Api.ResetCommandBuffer(_uploadCommands, 0), "vkResetCommandBuffer");
        var info = new CommandBufferBeginInfo
        {
            SType = StructureType.CommandBufferBeginInfo,
            Flags = CommandBufferUsageFlags.OneTimeSubmitBit
        };
        CheckResult(Api.BeginCommandBuffer(_uploadCommands, in info), "vkBeginCommandBuffer");
        _recordingUploads = true;
        _uploadOffset = 0;
        return _uploadCommands;
    }

    private CommandBuffer EndUploads()
    {
        var barrier = new MemoryBarrier
        {
            SType = StructureType.MemoryBarrier,
            SrcAccessMask = AccessFlags.TransferWriteBit,
            DstAccessMask = AccessFlags.MemoryReadBit
        };
        Api.CmdPipelineBarrier(_uploadCommands, PipelineStageFlags.TransferBit, PipelineStageFlags.AllCommandsBit,
            0, 1, &barrier, 0, null, 0, null);
        CheckResult(Api.EndCommandBuffer(_uploadCommands), "vkEndCommandBuffer");
        _recordingUploads = false;
        return _uploadCommands;
    }

    private void FlushUploads()
    {
        if (!_recordingUploads)
            return;

        var commands = EndUploads();
        var info = new SubmitInfo
        {
            SType = StructureType.SubmitInfo,
            CommandBufferCount = 1,
            PCommandBuffers = &commands
        };
        SubmitFrame(in info);
        WaitForFrame();
    }

    private int ReserveUpload(int size)
    {
        const int InitialCapacity = 2 * 1024 * 1024;
        const int MaxBatchSize = 32 * 1024 * 1024;
        BeginUploads();

        // Align texture copies to the largest supported texel size.
        int offset = checked((_uploadOffset + 15) & ~15);

        if (size > _upload.Capacity - offset)
        {
            if (_uploadOffset != 0)
            {
                FlushUploads();
                BeginUploads();
            }

            offset = 0;
            int capacity = Math.Max(size, Math.Max(InitialCapacity, Math.Min(_upload.Capacity, MaxBatchSize / 2) * 2));

            if (_upload.Capacity < capacity)
                AllocateTransferBuffer(ref _upload, capacity, BufferUsageFlags.TransferSrcBit);
        }

        _uploadOffset = offset + size;
        return offset;
    }

    private void UploadImmutable(VkBufferRes destination, ReadOnlySpan<byte> data)
    {
        int offset = ReserveUpload(data.Length);
        data.CopyTo(new Span<byte>(_upload.Data + offset, data.Length));
        var region = new BufferCopy { SrcOffset = (ulong)offset, Size = (ulong)data.Length };
        Api.CmdCopyBuffer(_uploadCommands, _upload.Buffer, destination.Handle, 1, in region);
    }

    private void UploadTexture(VkTextureRes texture, int subresource, int x, int y, int width, int height,
        int rowPitchBytes, ReadOnlySpan<byte> data)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(subresource);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(subresource, texture.ArrayLayers * texture.MipLevels);
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        int mip = subresource % texture.MipLevels;
        int layer = subresource / texture.MipLevels;
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, Math.Max(1, texture.Width >> mip) - x);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(height, Math.Max(1, texture.Height >> mip) - y);

        int rowBytes = checked(width * VkMapping.BytesPerPixel(texture.Format));
        ArgumentOutOfRangeException.ThrowIfLessThan(rowPitchBytes, rowBytes);

        if (data.Length < checked((height - 1) * rowPitchBytes + rowBytes))
            throw new ArgumentException("The pixel data does not cover the requested region.", nameof(data));

        int size = checked(rowBytes * height);
        int offset = ReserveUpload(size);
        var target = new Span<byte>(_upload.Data + offset, size);

        if (rowPitchBytes == rowBytes)
        {
            data[..size].CopyTo(target);
        }
        else
        {
            for (int row = 0; row < height; row++)
                data.Slice(row * rowPitchBytes, rowBytes).CopyTo(target[(row * rowBytes)..]);
        }

        TransitionImage(_uploadCommands, texture, ImageLayout.TransferDstOptimal);
        var region = new BufferImageCopy
        {
            BufferOffset = (ulong)offset,
            ImageSubresource = new ImageSubresourceLayers(texture.Aspect, (uint)mip, (uint)layer, 1),
            ImageOffset = new Offset3D(x, y, 0),
            ImageExtent = new Extent3D((uint)width, (uint)height, 1)
        };
        Api.CmdCopyBufferToImage(_uploadCommands, _upload.Buffer, texture.Image, ImageLayout.TransferDstOptimal, 1, in region);
        TransitionImage(_uploadCommands, texture, ImageLayout.ShaderReadOnlyOptimal);
    }
}
