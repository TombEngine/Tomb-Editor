using System;
using System.Numerics;
using Silk.NET.OpenGL;
using TombLib.Rendering.Graphics.Rhi;

namespace TombLib.Rendering.Graphics.Backends.OpenGL;

/// <summary>
/// Immediate-mode command "list" -- every method directly issues glXxx calls
/// on the active GL context. Kept for API parity with the deferred backends
/// (DX11 deferred context, Vulkan command buffer).
/// </summary>
public unsafe sealed class GLCommandList : ICommandList
{
    // The generated GLSL keeps the Vulkan binding numbers, where the first storage buffer follows
    // the uniform buffer, the texture and the sampler (VK_BINDING in the HLSL).
    private const uint FirstStorageBinding = 3;

    private readonly GLDevice _device;
    private GLPipelineRes?  _boundPipeline;
    private GLTextureRes? _resolveSource;
    private uint _resolveDestination;

    // Index-buffer state captured by SetIndexBuffer, consumed by DrawIndexed.
    private int _height;
    private IndexFormat _indexFormat;
    private int         _indexOffset;

    internal GLCommandList(GLDevice device) => _device = device;

    public bool TryBeginPass(in PassDesc desc)
    {
        int width = desc.ViewportWidth;
        int height = desc.ViewportHeight;
        var gl = _device.Gl;

        TextureHandle color;
        TextureHandle depth;

        if (desc.UseSwapchain)
        {
            var surface = _device.Swapchains[desc.Swapchain.Id];

            if (!GLDevice.WglMakeCurrentExt(surface.Hdc, _device.Hglrc))
                throw new InvalidOperationException("Unable to activate the OpenGL viewport.");

            color = surface.Color;
            depth = surface.Depth;
            _height = surface.Height;
            width = width > 0 ? width : surface.Width;
        }
        else
        {
            color = desc.ColorAttachments[0];
            depth = desc.DepthAttachment;
            var target = _device.Textures[color.Id];
            _height = target.Height;
            width = width > 0 ? width : target.Width;
        }

        if (color.IsValid)
        {
            var target = _device.Textures[color.Id];
            uint framebuffer = GetFramebuffer(target);
            uint depthTexture = depth.IsValid ? _device.Textures[depth.Id].Handle : 0;
            gl.NamedFramebufferTexture(framebuffer, FramebufferAttachment.DepthStencilAttachment, depthTexture, 0);
            gl.BindFramebuffer(FramebufferTarget.Framebuffer, framebuffer);

            if (gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer) != GLEnum.FramebufferComplete)
                throw new InvalidOperationException("Incomplete OpenGL framebuffer.");

            if (desc.UseSwapchain || desc.ResolveAttachment.IsValid)
            {
                _resolveSource = target;
                _resolveDestination = desc.UseSwapchain ? 0 : GetFramebuffer(_device.Textures[desc.ResolveAttachment.Id]);
            }
        }
        else
        {
            gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        }
        height = height > 0 ? height : _height;
        SetViewport(desc.ViewportX, desc.ViewportY, width, height);
        SetScissor(desc.ViewportX, desc.ViewportY, width, height);
        gl.Disable(EnableCap.ScissorTest);
        gl.ColorMask(true, true, true, true);
        // ---- Clears ----
        bool clearColor = desc.ColorLoadOps is { Length: > 0 } && desc.ColorLoadOps[0] == LoadOp.Clear;
        if (clearColor)
        {
            Vector4 clearValue = desc.ClearColors is { Length: > 0 } ? desc.ClearColors[0] : default;
            _device.Gl.ClearColor(clearValue.X, clearValue.Y, clearValue.Z, clearValue.W);
        }

        ClearBufferMask clearMask = 0;
        if (clearColor)
            clearMask |= ClearBufferMask.ColorBufferBit;
        if (desc.DepthLoadOp == LoadOp.Clear)
        {
            _device.Gl.ClearDepth(desc.ClearDepth);
            _device.Gl.ClearStencil(desc.ClearStencil);
            // GL requires depth writes to be enabled for a Clear to affect the
            // depth buffer. Toggle it on here; the bound pipeline's depth-write
            // mask gets re-applied by SetPipeline.
            _device.Gl.DepthMask(true);
            clearMask |= ClearBufferMask.DepthBufferBit | ClearBufferMask.StencilBufferBit;
        }
        if (clearMask != 0)
            _device.Gl.Clear(clearMask);

        return true;
    }

    private uint GetFramebuffer(GLTextureRes color)
    {
        if (color.FramebufferHandle == 0)
        {
            _device.Gl.CreateFramebuffers(1, out uint framebuffer);
            _device.Gl.NamedFramebufferTexture(framebuffer, FramebufferAttachment.ColorAttachment0, color.Handle, 0);
            color.FramebufferHandle = framebuffer;
        }

        return color.FramebufferHandle;
    }

    public void ClearDepth()
    {
        var gl = _device.Gl;
        gl.DepthMask(true);
        gl.ClearDepth(1.0);
        gl.Clear(ClearBufferMask.DepthBufferBit);

        if (_boundPipeline is { DepthWrite: false })
            gl.DepthMask(false);
    }

    public void EndPass()
    {
        if (_resolveSource is { } source)
        {
            var gl = _device.Gl;
            gl.Disable(EnableCap.ScissorTest);
            gl.BlitNamedFramebuffer(source.FramebufferHandle, _resolveDestination,
                0, 0, source.Width, source.Height, 0, 0, source.Width, source.Height,
                ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest);
            _resolveSource = null;
        }

        _boundPipeline = null;
    }

    public void SetPipeline(PipelineHandle pipeline)
    {
        var pipelineRes = _device.Pipelines[pipeline.Id];
        _boundPipeline  = pipelineRes;
        _device.Gl.UseProgram(pipelineRes.Program);
        _device.Gl.BindVertexArray(pipelineRes.Vao);

        // Depth.
        if (pipelineRes.DepthTest) _device.Gl.Enable(EnableCap.DepthTest);
        else                       _device.Gl.Disable(EnableCap.DepthTest);
        _device.Gl.DepthMask(pipelineRes.DepthWrite);
        _device.Gl.DepthFunc(pipelineRes.DepthFunc);

        // Cull.
        if (pipelineRes.CullEnable)
        {
            _device.Gl.Enable(EnableCap.CullFace);
            _device.Gl.CullFace(pipelineRes.CullMode == CullModeMaterial.Back
                                ? TriangleFace.Back : TriangleFace.Front);
        }
        else
        {
            _device.Gl.Disable(EnableCap.CullFace);
        }
        _device.Gl.FrontFace(pipelineRes.FrontFace);
        _device.Gl.PolygonMode(TriangleFace.FrontAndBack, pipelineRes.PolygonMode);

        // Depth bias.
        if (pipelineRes.DepthBias != 0)
        {
            _device.Gl.Enable(EnableCap.PolygonOffsetFill);
            _device.Gl.PolygonOffset(pipelineRes.SlopeScaledDepthBias, pipelineRes.DepthBias);
        }
        else
        {
            _device.Gl.Disable(EnableCap.PolygonOffsetFill);
        }

        // Blend.
        if (pipelineRes.BlendEnable)
        {
            _device.Gl.Enable(EnableCap.Blend);
            _device.Gl.BlendFuncSeparate(pipelineRes.BlendSrcRgb, pipelineRes.BlendDstRgb,
                                         pipelineRes.BlendSrcA,   pipelineRes.BlendDstA);
            _device.Gl.BlendEquationSeparate(pipelineRes.BlendOpRgb, pipelineRes.BlendOpA);
        }
        else
        {
            _device.Gl.Disable(EnableCap.Blend);
        }

        // Scissor.
        if (pipelineRes.ScissorEnable) _device.Gl.Enable(EnableCap.ScissorTest);
        else                           _device.Gl.Disable(EnableCap.ScissorTest);
    }

    public void SetBindings(in Bindings bindings)
    {
        // Constant buffers -> glBindBufferBase(GL_UNIFORM_BUFFER, slot, buffer).
        if (!bindings.ConstantBuffers.IsEmpty)
        {
            for (int i = 0; i < bindings.ConstantBuffers.Length && i < RhiLimits.MaxConstantBuffers; i++)
            {
                if (!bindings.ConstantBuffers[i].IsValid)
                    continue;
                var buffer = _device.Buffers[bindings.ConstantBuffers[i].Id];
                _device.Gl.BindBufferBase(BufferTargetARB.UniformBuffer, (uint)i, buffer.Handle);
            }
        }

        // Textures -> glBindTextureUnit(unit, texture).
        if (!bindings.Textures.IsEmpty)
        {
            for (int i = 0; i < bindings.Textures.Length && i < RhiLimits.MaxTextureBindings; i++)
            {
                if (!bindings.Textures[i].IsValid)
                    continue;
                var texture = _device.Textures[bindings.Textures[i].Id];
                _device.Gl.BindTextureUnit((uint)i, texture.Handle);
            }
        }

        // Samplers -> glBindSampler(unit, sampler). Sampler[i] binds to texture
        // unit i -- matching CreatePipeline, where the first sampler uniform is
        // assigned to unit 0, the second to unit 1, etc. The HLSL->SPIR-V->GLSL
        // pipeline produces one combined sampler per texture, so a 1:1 mapping
        // is correct.
        if (!bindings.Samplers.IsEmpty)
        {
            for (int i = 0; i < bindings.Samplers.Length && i < RhiLimits.MaxSamplerBindings; i++)
            {
                if (!bindings.Samplers[i].IsValid)
                    continue;
                var sampler = _device.Samplers[bindings.Samplers[i].Id];
                _device.Gl.BindSampler((uint)i, sampler.Handle);
            }
        }

        // Storage buffers -> glBindBufferBase(GL_SHADER_STORAGE_BUFFER, FirstStorageBinding + slot, buffer).
        if (!bindings.StorageBuffers.IsEmpty)
        {
            for (int i = 0; i < bindings.StorageBuffers.Length && i < RhiLimits.MaxStorageBuffers; i++)
            {
                if (!bindings.StorageBuffers[i].IsValid)
                    continue;
                var buffer = _device.Buffers[bindings.StorageBuffers[i].Id];
                _device.Gl.BindBufferBase(BufferTargetARB.ShaderStorageBuffer, FirstStorageBinding + (uint)i, buffer.Handle);
            }
        }
    }

    public void SetVertexBuffers(ReadOnlySpan<VertexBufferBinding> buffers)
    {
        if (buffers.IsEmpty || _boundPipeline == null)
            return;
        for (int i = 0; i < buffers.Length && i < RhiLimits.MaxVertexBuffers; i++)
        {
            var binding = buffers[i];
            uint handle = binding.Buffer.IsValid ? _device.Buffers[binding.Buffer.Id].Handle : 0;
            int  stride = i < _boundPipeline.VertexStrides.Length ? _boundPipeline.VertexStrides[i] : 0;
            _device.Gl.VertexArrayVertexBuffer(_boundPipeline.Vao, (uint)i, handle, binding.OffsetBytes, (uint)stride);
        }
    }

    public void SetIndexBuffer(BufferHandle buffer, IndexFormat format, int offsetBytes = 0)
    {
        if (_boundPipeline == null)
            return;
        uint handle = buffer.IsValid ? _device.Buffers[buffer.Id].Handle : 0;
        _device.Gl.VertexArrayElementBuffer(_boundPipeline.Vao, handle);
        _indexFormat = format;
        _indexOffset = offsetBytes;
    }

    public void PushConstants(ReadOnlySpan<byte> data)
    {
        if (!data.IsEmpty)
            throw new NotSupportedException("OpenGL pipelines use uniform buffers for draw constants.");
    }
    public void SetViewport(int x, int y, int width, int height, float minDepth = 0.0f, float maxDepth = 1.0f)
    {
        _device.Gl.Viewport(x, _height - y - height, (uint)width, (uint)height);
        _device.Gl.DepthRange(minDepth, maxDepth);
    }

    public void SetScissor(int x, int y, int width, int height)
    {
        _device.Gl.Scissor(x, _height - y - height, (uint)width, (uint)height);
    }

    public void Draw(int vertexCount, int instanceCount = 1, int firstVertex = 0, int firstInstance = 0)
    {
        if (_boundPipeline == null)
            return;
        if (instanceCount <= 1 && firstInstance == 0)
        {
            _device.Gl.DrawArrays(_boundPipeline.GlTopology, firstVertex, (uint)vertexCount);
        }
        else
        {
            _device.Gl.DrawArraysInstancedBaseInstance(_boundPipeline.GlTopology, firstVertex,
                (uint)vertexCount, (uint)instanceCount, (uint)firstInstance);
        }
    }

    public void DrawIndexed(int indexCount, int instanceCount = 1, int firstIndex = 0,
                            int baseVertex = 0, int firstInstance = 0)
    {
        if (_boundPipeline == null)
            return;
        var indexType = GLMapping.ToGl(_indexFormat);
        int indexSize = _indexFormat == IndexFormat.U16 ? 2 : 4;
        nint offset   = _indexOffset + firstIndex * indexSize;
        if (instanceCount <= 1 && firstInstance == 0 && baseVertex == 0)
        {
            _device.Gl.DrawElements(_boundPipeline.GlTopology, (uint)indexCount, indexType, (void*)offset);
        }
        else
        {
            _device.Gl.DrawElementsInstancedBaseVertexBaseInstance(_boundPipeline.GlTopology, (uint)indexCount,
                indexType, (void*)offset, (uint)instanceCount, baseVertex, (uint)firstInstance);
        }
    }

    public void UpdateBuffer(BufferHandle buffer, int offsetBytes, ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
            return;

        var bufferRes = _device.Buffers[buffer.Id];
        BufferDesc.ValidateWrite(bufferRes.Size, offsetBytes, data.Length);

        // glNamedBufferSubData is a synchronous, explicit upload -- the driver
        // handles GPU synchronisation for us, so it avoids the stale-frame
        // issues that persistent COHERENT mapping caused.
        fixed (byte* src = data)
            _device.Gl.NamedBufferSubData(bufferRes.Handle, offsetBytes, (nuint)data.Length, src);
    }

    public void PushDebugGroup(string name)
        => _device.Gl.PushDebugGroup(DebugSource.DebugSourceApplication, 0, (uint)name.Length, name);

    public void PopDebugGroup()
        => _device.Gl.PopDebugGroup();
}
