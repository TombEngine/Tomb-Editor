using Silk.NET.Vulkan;
using System.Collections.Generic;
using VkBuffer = Silk.NET.Vulkan.Buffer;
using RhiFormat = TombLib.Rendering.Graphics.Rhi.Format;
using RhiBufferUsage = TombLib.Rendering.Graphics.Rhi.BufferUsage;
using RhiBufferBindFlags = TombLib.Rendering.Graphics.Rhi.BufferBindFlags;
using RhiTextureBindFlags = TombLib.Rendering.Graphics.Rhi.TextureBindFlags;

namespace TombLib.Rendering.Graphics.Backends.Vulkan;

// Internal data containers held by VkDevice's resource pools. Each owns its
// raw Vulkan handles + the memory allocation that backs it. None of these
// are exposed across the RHI surface; callers see only opaque handles.

internal sealed class VkBufferRes
{
    public VkBuffer       Handle;
    public DeviceMemory   Memory;
    public ulong          Size;
    public unsafe void*   Mapped;        // non-null for host-visible buffers (persistently mapped)
    public RhiBufferUsage Usage;
    public RhiBufferBindFlags BindFlags;
}

internal class VkImageRes
{
    public Image           Image;
    public ImageView       View;
    public DeviceMemory    Memory;
}

internal sealed class VkTextureRes : VkImageRes
{
    public RhiFormat       Format;        // RHI format (not VkFormat)
    public int             Width, Height;
    public int             MipLevels;
    public int             ArrayLayers;
    public int             Samples;
    public RhiTextureBindFlags BindFlags;
    public ImageAspectFlags Aspect;       // COLOR | DEPTH
    public ImageLayout     CurrentLayout; // tracked so we transition correctly when written / read
}

internal sealed class VkSamplerRes
{
    public Sampler Handle;
}

internal sealed class VkPipelineRes(Rhi.PipelineDesc description)
{
    public readonly Rhi.PipelineDesc Description = description;
    public readonly Dictionary<ulong, Pipeline> Variants = [];
    public ulong LastPass;
    public Pipeline LastPipeline;
}

internal sealed class VkSwapchainRes
{
    public SurfaceKHR     Surface;
    public SwapchainKHR   SwapchainHandle;
    public Silk.NET.Vulkan.Format SwapchainFormat; // Vulkan format chosen at create time
    public Image[]        ColorImages = System.Array.Empty<Image>();
    public ImageView[]    ColorViews  = System.Array.Empty<ImageView>();
    public ImageLayout[]  ImageLayouts = System.Array.Empty<ImageLayout>();

    public readonly VkImageRes Depth = new();
    public readonly VkImageRes MsaaColor = new();
    public RhiFormat DepthFormat;
    public int RequestedSamples;

    public RenderPass     RenderPass;
    public Framebuffer[]  Framebuffers = System.Array.Empty<Framebuffer>();

    // One "render finished" semaphore PER swapchain image. A single shared
    // semaphore is illegal: the present of one image may still be consuming
    // it when the submit for the next image re-signals it
    // (VUID-vkQueueSubmit-pSignalSemaphores-00067). Indexing by image means a
    // semaphore is only reused once its image has been re-acquired, which
    // already implies its previous present completed.
    public Semaphore[]    RenderFinishedSemaphores = System.Array.Empty<Semaphore>();

    public int            Width, Height, Samples;
    public RhiFormat      ColorFormat;       // RHI format
    public bool           VSync;
    public System.IntPtr  WindowHandle;
    public uint           CurrentImageIndex;
    public bool           ImageAcquired;
    public Semaphore      ImageAvailable;
    public bool           NeedsRebuild;
    public bool           ResizePending;
    public int            RequestedWidth, RequestedHeight;
}
