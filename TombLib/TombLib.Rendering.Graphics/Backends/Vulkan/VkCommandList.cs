using System;
using System.Numerics;
using Silk.NET.Vulkan;
using TombLib.Rendering.Graphics.Rhi;
using VkBuffer = Silk.NET.Vulkan.Buffer;

namespace TombLib.Rendering.Graphics.Backends.Vulkan;

/// <summary>
/// Records commands into the device's single per-frame command buffer.
/// One-shot -- instantiated by <see cref="VkDevice.BeginCommandList"/> and
/// finalised by <see cref="VkDevice.Submit"/>.
///
/// <para>The backend records into one shared command buffer, so only one
/// command list can be live at a time. When a new <see cref="VkDevice.BeginCommandList"/>
/// supersedes this one -- typically a re-entrant render (an offscreen preview
/// drawn during the main viewport's frame) -- the device marks the old list
/// <see cref="Disowned"/>. A disowned list's methods all become no-ops: its
/// command buffer has been reset under it, so recording into it (e.g.
/// <c>vkCmdEndRenderPass</c> with no active pass) would crash the driver.</para>
/// </summary>
public unsafe sealed class VkCommandList : ICommandList
{
    private readonly VkDevice      _device;
    private readonly CommandBuffer _commandBuffer;

    private int _passSamples;
    private RenderPass _renderPass;
    private Rect2D _renderArea;
    private bool _measuring;
    internal bool TimingRecorded { get; private set; }
    private PipelineHandle _boundPipeline;
    private VertexBufferBinding _firstVertexBuffer;
    private bool            _passActive;

    /// <summary>
    /// Set by the device once a newer command list has taken over the shared
    /// command buffer. Every method below early-outs while this is true.
    /// </summary>
    internal bool Disowned;

    // All graphics pipelines use the same four bindings in SharedPipelineLayout.
    internal readonly record struct DescriptorKey(BufferHandle Uniform, TextureHandle Texture, SamplerHandle Sampler, BufferHandle Storage);

    private DescriptorKey _bindings;
    private DescriptorKey? _boundDescriptors;

    /// <summary>Swapchain acquired this frame (for Submit's semaphore wait + Present sync).</summary>
    internal VkSwapchainRes? AcquiredSwapchain;

    internal VkCommandList(VkDevice device, CommandBuffer commandBuffer)
    {
        _device        = device;
        _commandBuffer = commandBuffer;
    }

    internal void Finish()
    {
        if (Disowned)
            return;
        if (_passActive) EndPass();
    }

    // ==================================================================== Pass

    public bool TryBeginPass(in PassDesc desc)
    {
        if (Disowned)
            return false;

        Framebuffer framebuffer;
        int width, height;

        if (desc.UseSwapchain)
        {
            var swapchain = _device.Acquire(desc.Swapchain);

            if (swapchain is null)
                return false;

            AcquiredSwapchain = swapchain;
            _passSamples = swapchain.Samples;
            _renderPass = swapchain.RenderPass;
            framebuffer = swapchain.Framebuffers[swapchain.CurrentImageIndex];
            width = swapchain.Width;
            height = swapchain.Height;
        }
        else
        {
            (_renderPass, framebuffer, width, height, _passSamples) = _device.GetOffscreenTarget(desc);
        }

        if (desc.ViewportWidth > 0)
            width = desc.ViewportWidth;

        if (desc.ViewportHeight > 0)
            height = desc.ViewportHeight;

        int attachmentCount = _passSamples > 1 ? 3 : 2;
        var clearValues = stackalloc ClearValue[3];
        Vector4 clearColor = desc.ClearColors is { Length: > 0 } ? desc.ClearColors[0] : default;
        clearValues[0] = new ClearValue { Color = new ClearColorValue(clearColor.X, clearColor.Y, clearColor.Z, clearColor.W) };
        clearValues[1] = new ClearValue { DepthStencil = new ClearDepthStencilValue(desc.ClearDepth, desc.ClearStencil) };
        clearValues[2] = default;

        var passBeginInfo = new RenderPassBeginInfo
        {
            SType           = StructureType.RenderPassBeginInfo,
            RenderPass      = _renderPass,
            Framebuffer     = framebuffer,
            RenderArea      = new Rect2D(new Offset2D(desc.ViewportX, desc.ViewportY),
                                         new Extent2D((uint)width, (uint)height)),
            ClearValueCount = (uint)attachmentCount,
            PClearValues    = clearValues,
        };
        _measuring = !TimingRecorded && _device.MeasureGpuTime && _device.SupportsGpuTiming;

        if (_measuring)
            _device.BeginTiming(_commandBuffer);

        _device.Api.CmdBeginRenderPass(_commandBuffer, in passBeginInfo, SubpassContents.Inline);
        _renderArea = passBeginInfo.RenderArea;
        _passActive = true;

        // Default viewport + scissor cover the pass area; pipelines declare
        // viewport / scissor as dynamic state.
        SetViewport(desc.ViewportX, desc.ViewportY, width, height);
        SetScissor(desc.ViewportX, desc.ViewportY, width, height);
        return true;
    }

    public void ClearDepth()
    {
        if (Disowned || !_passActive)
            return;

        var attachment = new ClearAttachment
        {
            AspectMask = ImageAspectFlags.DepthBit,
            ClearValue = new ClearValue { DepthStencil = new ClearDepthStencilValue(1.0f, 0) }
        };
        var area = new ClearRect { Rect = _renderArea, LayerCount = 1 };
        _device.Api.CmdClearAttachments(_commandBuffer, 1, &attachment, 1, &area);
    }

    public void EndPass()
    {
        if (Disowned || !_passActive)
            return;
        _device.Api.CmdEndRenderPass(_commandBuffer);

        if (_measuring)
        {
            _device.EndTiming(_commandBuffer);
            TimingRecorded = true;
        }

        _passActive    = false;
        _boundPipeline = default;
    }

    // =================================================== Pipeline / bindings

    public void SetPipeline(PipelineHandle pipeline)
    {
        if (Disowned)
            return;

        if (_boundPipeline == pipeline && pipeline.IsValid)
            return;

        var resource = _device.Pipelines[pipeline.Id];
        var handle = _device.GetPipeline(resource, _renderPass, _passSamples);
        _device.Api.CmdBindPipeline(_commandBuffer, PipelineBindPoint.Graphics, handle);
        _boundPipeline = pipeline;
    }

    public void SetBindings(in Bindings bindings)
    {
        if (Disowned)
            return;

        _bindings = new DescriptorKey(
            bindings.ConstantBuffers.IsEmpty ? default : bindings.ConstantBuffers[0],
            bindings.Textures.IsEmpty ? default : bindings.Textures[0],
            bindings.Samplers.IsEmpty ? default : bindings.Samplers[0],
            bindings.StorageBuffers.IsEmpty ? default : bindings.StorageBuffers[0]);
    }

    private void EnsureDescriptorSet()
    {
        if (!_boundPipeline.IsValid || _boundDescriptors == _bindings)
            return;

        if (!_device.FrameDescriptors.TryGetValue(_bindings, out var set))
        {
            set = _device.AllocateDescriptorSet();
            WriteDescriptors(set);
            _device.FrameDescriptors.Add(_bindings, set);
        }

        _device.Api.CmdBindDescriptorSets(_commandBuffer, PipelineBindPoint.Graphics,
            _device.SharedPipelineLayout, 0, 1, in set, 0, null);
        _boundDescriptors = _bindings;
    }

    private void WriteDescriptors(DescriptorSet set)
    {
        // Layout binding numbers match the HLSL VK_BINDING values:
        //   binding 0 = ConstantBuffers[0]  (ViewParams cbuf)
        //   binding 1 = Textures[0]         (Atlas)
        //   binding 2 = Samplers[0]         (AtlasSamp)
        //   binding 3 = StorageBuffers[0]   (read-only StructuredBuffer)
        // Bindings beyond slot 0 of each category are ignored for now -- if a
        // shader needs them, the VK_BINDING decoration, DescriptorKey and this
        // mapping must grow together.
        var writes = stackalloc WriteDescriptorSet[4];
        DescriptorBufferInfo bufferInfo  = default;
        DescriptorImageInfo  imageInfo   = default;
        DescriptorImageInfo  samplerInfo = default;
        DescriptorBufferInfo storageInfo = default;
        int writeCount = 0;

        if (_bindings.Uniform.IsValid)
        {
            var buffer = _device.Buffers[_bindings.Uniform.Id];
            bufferInfo = new DescriptorBufferInfo { Buffer = buffer.Handle, Offset = 0, Range = buffer.Size };
            writes[writeCount++] = new WriteDescriptorSet
            {
                SType           = StructureType.WriteDescriptorSet,
                DstSet          = set,
                DstBinding      = 0,
                DescriptorType  = DescriptorType.UniformBuffer,
                DescriptorCount = 1,
                PBufferInfo     = &bufferInfo,
            };
        }
        if (_bindings.Texture.IsValid)
        {
            var texture = _device.Textures[_bindings.Texture.Id];
            imageInfo = new DescriptorImageInfo
            {
                ImageView   = texture.View,
                ImageLayout = ImageLayout.ShaderReadOnlyOptimal,
            };
            writes[writeCount++] = new WriteDescriptorSet
            {
                SType           = StructureType.WriteDescriptorSet,
                DstSet          = set,
                DstBinding      = 1,
                DescriptorType  = DescriptorType.SampledImage,
                DescriptorCount = 1,
                PImageInfo      = &imageInfo,
            };
        }
        if (_bindings.Sampler.IsValid)
        {
            var sampler = _device.Samplers[_bindings.Sampler.Id];
            samplerInfo = new DescriptorImageInfo { Sampler = sampler.Handle };
            writes[writeCount++] = new WriteDescriptorSet
            {
                SType           = StructureType.WriteDescriptorSet,
                DstSet          = set,
                DstBinding      = 2,
                DescriptorType  = DescriptorType.Sampler,
                DescriptorCount = 1,
                PImageInfo      = &samplerInfo,
            };
        }
        if (_bindings.Storage.IsValid)
        {
            var buffer = _device.Buffers[_bindings.Storage.Id];
            storageInfo = new DescriptorBufferInfo { Buffer = buffer.Handle, Offset = 0, Range = buffer.Size };
            writes[writeCount++] = new WriteDescriptorSet
            {
                SType           = StructureType.WriteDescriptorSet,
                DstSet          = set,
                DstBinding      = 3,
                DescriptorType  = DescriptorType.StorageBuffer,
                DescriptorCount = 1,
                PBufferInfo     = &storageInfo,
            };
        }

        if (writeCount > 0)
            _device.Api.UpdateDescriptorSets(_device.Device, (uint)writeCount, writes, 0, null);
    }

    public void SetVertexBuffers(ReadOnlySpan<VertexBufferBinding> buffers)
    {
        if (Disowned || buffers.IsEmpty || !_boundPipeline.IsValid)
            return;

        // Instanced draws often change only the instance range in slot one.
        var first = buffers[0];
        int start = first.Buffer == _firstVertexBuffer.Buffer && first.OffsetBytes == _firstVertexBuffer.OffsetBytes ? 1 : 0;
        int count = Math.Min(buffers.Length, RhiLimits.MaxVertexBuffers) - start;

        if (count == 0)
            return;

        var vertexBuffers = stackalloc VkBuffer[RhiLimits.MaxVertexBuffers];
        var offsets = stackalloc ulong[RhiLimits.MaxVertexBuffers];

        for (int i = 0; i < count; i++)
        {
            var binding = buffers[start + i];
            vertexBuffers[i] = binding.Buffer.IsValid ? _device.Buffers[binding.Buffer.Id].Handle : default;
            offsets[i] = (ulong)binding.OffsetBytes;
        }

        _device.Api.CmdBindVertexBuffers(_commandBuffer, (uint)start, (uint)count, vertexBuffers, offsets);
        _firstVertexBuffer = first;
    }

    public void SetIndexBuffer(BufferHandle buffer, IndexFormat format, int offsetBytes = 0)
    {
        if (Disowned || !buffer.IsValid)
            return;
        var bufferRes = _device.Buffers[buffer.Id];
        _device.Api.CmdBindIndexBuffer(_commandBuffer, bufferRes.Handle, (ulong)offsetBytes,
                                       format == IndexFormat.U16 ? IndexType.Uint16 : IndexType.Uint32);
    }

    public void PushConstants(ReadOnlySpan<byte> data)
    {
        if (Disowned || data.IsEmpty || !_boundPipeline.IsValid)
            return;
        fixed (byte* pData = data)
            _device.Api.CmdPushConstants(_commandBuffer, _device.SharedPipelineLayout,
                                         ShaderStageFlags.VertexBit | ShaderStageFlags.FragmentBit,
                                         0, (uint)data.Length, pData);
    }

    public void SetViewport(int x, int y, int width, int height, float minDepth = 0.0f, float maxDepth = 1.0f)
    {
        if (Disowned)
            return;

        // Y-axis compensation is done at SPIR-V level via the DXC
        // `-fvk-invert-y` build flag, so the viewport stays in standard
        // Vulkan orientation (Y down, positive height). This keeps the
        // triangle winding the same as DX11, so CullMode.Back +
        // FrontFace.Clockwise work without inversion.
        var viewport = new Viewport
        {
            X        = x,        Y        = y,
            Width    = width,    Height   = height,
            MinDepth = minDepth, MaxDepth = maxDepth,
        };
        _device.Api.CmdSetViewport(_commandBuffer, 0, 1, in viewport);
    }

    public void SetScissor(int x, int y, int width, int height)
    {
        if (Disowned)
            return;
        var scissor = new Rect2D(new Offset2D(x, y), new Extent2D((uint)width, (uint)height));
        _device.Api.CmdSetScissor(_commandBuffer, 0, 1, in scissor);
    }

    public void Draw(int vertexCount, int instanceCount = 1, int firstVertex = 0, int firstInstance = 0)
    {
        if (Disowned)
            return;
        EnsureDescriptorSet();
        _device.Api.CmdDraw(_commandBuffer, (uint)vertexCount, (uint)Math.Max(1, instanceCount),
                            (uint)firstVertex, (uint)firstInstance);
    }

    public void DrawIndexed(int indexCount, int instanceCount = 1, int firstIndex = 0,
                            int baseVertex = 0, int firstInstance = 0)
    {
        if (Disowned)
            return;
        EnsureDescriptorSet();
        _device.Api.CmdDrawIndexed(_commandBuffer, (uint)indexCount, (uint)Math.Max(1, instanceCount),
                                   (uint)firstIndex, baseVertex, (uint)firstInstance);
    }

    public void UpdateBuffer(BufferHandle buffer, int offsetBytes, ReadOnlySpan<byte> data)
    {
        if (Disowned || data.IsEmpty)
            return;

        var bufferRes = _device.Buffers[buffer.Id];
        BufferDesc.ValidateWrite(checked((int)bufferRes.Size), offsetBytes, data.Length);

        // Dynamic buffers: write directly into the persistently-mapped region.
        // No barrier needed because HOST_COHERENT memory is visible to the GPU
        // without an explicit flush. Callers are expected to call UpdateBuffer
        // outside an active render pass -- but since dynamic vertex buffers are
        // typically written then used in the same pass, that case is tolerated
        // (mapping is unaffected by the render pass).
        if (bufferRes.Mapped != null)
        {
            fixed (byte* src = data)
                System.Buffer.MemoryCopy(src, (byte*)bufferRes.Mapped + offsetBytes,
                                         (long)bufferRes.Size - offsetBytes, data.Length);
            return;
        }

        // Static (DEVICE_LOCAL) buffer: CmdUpdateBuffer is limited to 65536
        // bytes and is only valid outside a render pass. For larger updates
        // the caller should supply a staging buffer at creation time.
        if (data.Length > 65536)
            throw new InvalidOperationException(
                "UpdateBuffer on a non-dynamic buffer is limited to 65536 bytes (use Immutable + create-time data for larger).");
        if (_passActive)
            throw new InvalidOperationException("UpdateBuffer on a non-dynamic buffer cannot be called inside a render pass.");
        fixed (byte* src = data)
            _device.Api.CmdUpdateBuffer(_commandBuffer, bufferRes.Handle, (ulong)offsetBytes, (ulong)data.Length, src);
    }

    public void PushDebugGroup(string name) { /* no-op (debug-utils integration TBD) */ }
    public void PopDebugGroup()             { /* no-op */ }
}
