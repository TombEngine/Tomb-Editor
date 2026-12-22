using System;

namespace TombLib.Rendering.Graphics.Rhi;

/// <summary>
/// Identifies the underlying graphics API a backend talks to.
/// </summary>
public enum RhiBackendKind : byte
{
    DirectX11,
    Vulkan,
    OpenGL,
}

/// <summary>
/// Per-backend feature switches. The renderer core inspects these to choose
/// the best path (e.g. instancing always; structured buffers only when
/// supported). All current targets (DX11, Vulkan, OpenGL 4.5) provide the
/// full set, so this struct is mostly future-proofing.
/// </summary>
public readonly struct RhiCapabilities
{
    public readonly RhiBackendKind Backend;
    public readonly bool SupportsInstancedDraw;
    public readonly bool SupportsStructuredBuffers;
    public readonly bool SupportsNativePushConstants;  // true only on Vulkan
    public readonly bool SupportsAnisotropicFiltering;
    public readonly bool SupportsDebugMarkers;
    public readonly int  MaxTextureSize;
    public readonly int  MaxTextureArrayLayers;

    /// <summary>Dynamic vertex writes preserve other ranges and go directly to mapped memory.</summary>
    public readonly bool SupportsMappedVertexWrites;

    /// <summary>Pipelines can rasterize triangles as their edges (<see cref="FillMode.Wireframe"/>).</summary>
    public readonly bool SupportsWireframe;

    public RhiCapabilities(RhiBackendKind backend, bool instanced, bool structured,
                           bool nativePush, bool anisotropy, bool debugMarkers,
                           int maxTexSize, int maxArrayLayers, bool mappedVertexWrites = false, bool wireframe = true)
    {
        Backend                     = backend;
        SupportsInstancedDraw       = instanced;
        SupportsStructuredBuffers   = structured;
        SupportsNativePushConstants = nativePush;
        SupportsAnisotropicFiltering= anisotropy;
        SupportsDebugMarkers        = debugMarkers;
        MaxTextureSize              = maxTexSize;
        MaxTextureArrayLayers       = maxArrayLayers;
        SupportsMappedVertexWrites  = mappedVertexWrites;
        SupportsWireframe           = wireframe;
    }
}

/// <summary>
/// Thin GPU device facade. The renderer core only ever talks to this
/// interface; concrete backends (DX11, Vulkan, OpenGL) implement it.
///
/// <para>Threading: methods are intended to be called from a single
/// rendering thread. Resource creation may be safely called from any thread
/// where the backend supports it (DX11 device is thread-safe for create
/// calls; Vulkan uses external synchronisation).</para>
///
/// <para>Lifetime: every <c>Create*</c> returns a handle that must be released
/// with the corresponding <c>Destroy*</c> when no longer used. The device
/// itself owns all GPU objects and frees anything still alive on
/// <see cref="Dispose"/>.</para>
/// </summary>
public interface IRhiDevice : IDisposable
{
    /// <summary>Backend kind + feature switches.</summary>
    RhiCapabilities Capabilities { get; }
    int SampleCount { get; }

    /// <summary>Driver-reported name of the adapter used by this device, when available.</summary>
    string? AdapterName { get; }

    // -- Resource creation -------------------------------------------------

    BufferHandle    CreateBuffer(in BufferDesc desc, ReadOnlySpan<byte> initialData);
    TextureHandle   CreateTexture(in TextureDesc desc, ReadOnlySpan<byte> initialData);
    SamplerHandle   CreateSampler(in SamplerDesc desc);
    PipelineHandle  CreatePipeline(PipelineDesc desc);
    SwapchainHandle CreateSwapchain(in SwapchainDesc desc);

    // -- Resource updates --------------------------------------------------

    /// <summary>
    /// Copy the layers of an uploaded, single-mip sampled color image into the first layers
    /// of a matching array before the next draw. Both textures remain available for sampling.
    /// </summary>
    void CopyTextureLayers(TextureHandle source, TextureHandle destination);

    /// <summary>Resize an existing swapchain (window resize event).</summary>
    void ResizeSwapchain(SwapchainHandle swapchain, int width, int height);

    /// <summary>
    /// Upload a region of a texture from CPU memory. Mip / array layer
    /// addressing is collapsed into a single subresource index in
    /// DX11 fashion: <c>subresource = mip + layer * mipLevels</c>.
    /// </summary>
    void UpdateTexture(TextureHandle texture, int subresource,
                       int x, int y, int width, int height,
                       int rowPitchBytes, ReadOnlySpan<byte> data);

    /// <summary>
    /// Submit the offscreen frame and copy its resolved color target
    /// into the supplied tightly packed buffer (no row padding).
    /// Forces a CPU/GPU sync -- use only for thumbnail capture / debug.
    /// </summary>
    void SubmitAndReadTexture(ICommandList commands, TextureHandle texture, Span<byte> destination);

    /// <summary>Clear a sampled color texture from the specified layer through the last layer to transparent black.</summary>
    void ClearTexture(TextureHandle texture, int firstLayer = 0);

    /// <summary>Synchronously read one uploaded color layer for diagnostics without ending the active frame.</summary>
    void ReadTextureLayer(TextureHandle texture, int layer, Span<byte> destination);

    /// <summary>Reuses the pass attachments and returns tightly packed frames in draw order.</summary>
    void DrawAndReadFrames(in PassDesc pass, int count, Action<ICommandList, int> draw, Span<byte> destination)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        int stride = checked(pass.ViewportWidth * pass.ViewportHeight * 4);
        ArgumentOutOfRangeException.ThrowIfLessThan(destination.Length, checked(stride * count));
        var target = pass.ResolveAttachment.IsValid ? pass.ResolveAttachment : pass.ColorAttachments[0];

        for (int i = 0; i < count; i++)
        {
            var commands = BeginCommandList();

            if (!commands.TryBeginPass(pass))
                throw new InvalidOperationException("The offscreen render target is unavailable.");

            draw(commands, i);
            commands.EndPass();
            SubmitAndReadTexture(commands, target, destination.Slice(i * stride, stride));
        }
    }

    // -- Resource destruction ---------------------------------------------

    void Destroy(BufferHandle handle);
    void Destroy(TextureHandle handle);
    void Destroy(SamplerHandle handle);
    void Destroy(PipelineHandle handle);
    void Destroy(SwapchainHandle handle);

    // -- Command submission -----------------------------------------------

    /// <summary>Start recording a one-shot command list.</summary>
    ICommandList BeginCommandList();

    /// <summary>Submit a recorded command list for execution.</summary>
    void Submit(ICommandList commandList);

    /// <summary>Returns false if the submitted frame was discarded and should be redrawn.</summary>
    bool Present(SwapchainHandle swapchain);

    /// <summary>
    /// Block the CPU until previously submitted work is finished. Used at
    /// shutdown and around resize / device-lost handling. Avoid in the
    /// per-frame hot path.
    /// </summary>
    void WaitIdle();
}
