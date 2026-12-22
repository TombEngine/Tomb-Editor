using TombLib.Rendering.Graphics.Rhi;

namespace TombEditor.Tests.Characterization;

/// <summary>
/// A graphics device that draws nothing and keeps what a renderer hands to it: the content of each buffer and the buffers that were drawn. The buffers have the names that the renderers give them, so
/// a test reads what a renderer decided without a graphics card.
/// </summary>
internal sealed class RecordingDevice : IRhiDevice, ICommandList
{
    private readonly Dictionary<uint, string> _buffers = [];
    private readonly Dictionary<string, byte[]> _written = new(StringComparer.Ordinal);
    private readonly List<string> _drawn = [];

    private string[] _bound = [];
    private uint _lastHandle;

    /// <inheritdoc/>
    public RhiCapabilities Capabilities { get; } = new(RhiBackendKind.Vulkan, true, true, true, true, false, 16384, 2048);

    /// <inheritdoc/>
    public int SampleCount => 1;

    /// <inheritdoc/>
    public string? AdapterName => null;

    /// <summary>Gets the names of the buffers that were drawn since the last <see cref="Clear"/>.</summary>
    public IReadOnlyList<string> Drawn => _drawn;

    /// <summary>Gets what was written to a buffer last, or nothing when it was not written.</summary>
    /// <param name="name">The name of the buffer.</param>
    /// <returns>The bytes.</returns>
    public ReadOnlySpan<byte> Written(string name)
        => _written.GetValueOrDefault(name);

    /// <summary>Forgets what was drawn and written.</summary>
    public void Clear()
    {
        _drawn.Clear();
        _written.Clear();
    }

    /// <inheritdoc/>
    public BufferHandle CreateBuffer(in BufferDesc desc, ReadOnlySpan<byte> initialData)
    {
        var handle = new BufferHandle(++_lastHandle);
        string name = desc.DebugName ?? string.Empty;

        _buffers.Add(handle.Id, name);

        if (!initialData.IsEmpty)
            _written[name] = initialData.ToArray();

        return handle;
    }

    /// <inheritdoc/>
    public TextureHandle CreateTexture(in TextureDesc desc, ReadOnlySpan<byte> initialData)
        => new(++_lastHandle);

    /// <inheritdoc/>
    public SamplerHandle CreateSampler(in SamplerDesc desc)
        => new(++_lastHandle);

    /// <inheritdoc/>
    public PipelineHandle CreatePipeline(PipelineDesc desc)
        => new(++_lastHandle);

    /// <inheritdoc/>
    public SwapchainHandle CreateSwapchain(in SwapchainDesc desc)
        => new(++_lastHandle);

    /// <inheritdoc/>
    public void UpdateBuffer(BufferHandle buffer, int offsetBytes, ReadOnlySpan<byte> data)
    {
        string name = _buffers[buffer.Id];
        byte[] content = _written.GetValueOrDefault(name) ?? [];

        if (content.Length < offsetBytes + data.Length)
            Array.Resize(ref content, offsetBytes + data.Length);

        data.CopyTo(content.AsSpan(offsetBytes));
        _written[name] = content;
    }

    /// <inheritdoc/>
    public void SetVertexBuffers(ReadOnlySpan<VertexBufferBinding> buffers)
    {
        _bound = new string[buffers.Length];

        for (int index = 0; index < buffers.Length; index++)
            _bound[index] = _buffers.GetValueOrDefault(buffers[index].Buffer.Id, string.Empty);
    }

    /// <inheritdoc/>
    public void Draw(int vertexCount, int instanceCount = 1, int firstVertex = 0, int firstInstance = 0)
        => _drawn.AddRange(_bound);

    /// <inheritdoc/>
    public void DrawIndexed(int indexCount, int instanceCount = 1, int firstIndex = 0, int baseVertex = 0, int firstInstance = 0)
        => _drawn.AddRange(_bound);

    /// <inheritdoc/>
    public ICommandList BeginCommandList()
        => this;

    /// <inheritdoc/>
    public bool TryBeginPass(in PassDesc desc)
        => true;

    /// <inheritdoc/>
    public bool Present(SwapchainHandle swapchain)
        => true;

    /// <inheritdoc/>
    public void CopyTextureLayers(TextureHandle source, TextureHandle destination) { }

    /// <inheritdoc/>
    public void ResizeSwapchain(SwapchainHandle swapchain, int width, int height) { }

    /// <inheritdoc/>
    public void UpdateTexture(TextureHandle texture, int subresource, int x, int y, int width, int height, int rowPitchBytes, ReadOnlySpan<byte> data) { }

    /// <inheritdoc/>
    public void SubmitAndReadTexture(ICommandList commands, TextureHandle texture, Span<byte> destination)
        => destination.Clear();

    /// <inheritdoc/>
    public void ClearTexture(TextureHandle texture, int firstLayer = 0) { }

    /// <inheritdoc/>
    public void ReadTextureLayer(TextureHandle texture, int layer, Span<byte> destination)
        => destination.Clear();

    /// <inheritdoc/>
    public void Destroy(BufferHandle handle) { }

    /// <inheritdoc/>
    public void Destroy(TextureHandle handle) { }

    /// <inheritdoc/>
    public void Destroy(SamplerHandle handle) { }

    /// <inheritdoc/>
    public void Destroy(PipelineHandle handle) { }

    /// <inheritdoc/>
    public void Destroy(SwapchainHandle handle) { }

    /// <inheritdoc/>
    public void Submit(ICommandList commandList) { }

    /// <inheritdoc/>
    public void WaitIdle() { }

    /// <inheritdoc/>
    public void ClearDepth() { }

    /// <inheritdoc/>
    public void EndPass() { }

    /// <inheritdoc/>
    public void SetPipeline(PipelineHandle pipeline) { }

    /// <inheritdoc/>
    public void SetBindings(in Bindings bindings) { }

    /// <inheritdoc/>
    public void SetIndexBuffer(BufferHandle buffer, IndexFormat format, int offsetBytes = 0) { }

    /// <inheritdoc/>
    public void PushConstants(ReadOnlySpan<byte> data) { }

    /// <inheritdoc/>
    public void SetViewport(int x, int y, int width, int height, float minDepth = 0.0f, float maxDepth = 1.0f) { }

    /// <inheritdoc/>
    public void SetScissor(int x, int y, int width, int height) { }

    /// <inheritdoc/>
    public void PushDebugGroup(string name) { }

    /// <inheritdoc/>
    public void PopDebugGroup() { }

    /// <inheritdoc/>
    public void Dispose() { }
}
