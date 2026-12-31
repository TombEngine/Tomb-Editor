using System;
using Silk.NET.Core;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;
using TombLib.Rendering.Graphics.Rhi;
using SwapchainDesc = TombLib.Rendering.Graphics.Rhi.SwapchainDesc;
using VkFormat = Silk.NET.Vulkan.Format;

namespace TombLib.Rendering.Graphics.Backends.Vulkan;

// Swapchain management for the Vulkan backend: the native surface, the
// swapchain images and views, the depth attachment and (for MSAA) the
// off-screen multisampled colour target, plus the framebuffers.
public unsafe sealed partial class VkDevice
{
    /// <summary>Number of native swapchains created across all viewports on this device.</summary>
    public int SwapchainCreationCount { get; private set; }

    public SwapchainHandle CreateSwapchain(in SwapchainDesc desc)
    {
        var surface = CreateSurface(desc);

        var swapchain = new VkSwapchainRes
        {
            Surface     = surface,
            ColorFormat = desc.ColorFormat,
            DepthFormat = desc.DepthFormat,
            RequestedSamples = desc.Samples > 1 ? SampleCount : 1,
            VSync       = desc.VSync,
            WindowHandle        = desc.WindowHandle,
            RequestedWidth = desc.Width,
            RequestedHeight = desc.Height,
        };
        try
        {
            CheckResult(KhrSurface.GetPhysicalDeviceSurfaceSupport(PhysicalDevice, GraphicsQueueFamily, surface, out var supported),
                "vkGetPhysicalDeviceSurfaceSupportKHR");

            if (!supported)
                throw new InvalidOperationException("Selected queue family cannot present to the window surface.");

            if (TryGetExtent(swapchain, out var capabilities, out var extent))
                CreateSwapchainResources(swapchain, default, capabilities, extent);
            else
                swapchain.NeedsRebuild = true;
        }
        catch
        {
            DestroySwapchainInternal(swapchain);
            throw;
        }

        uint id = AllocHandle();
        Swapchains[id] = swapchain;
        return new SwapchainHandle(id);
    }

    private bool TryGetExtent(VkSwapchainRes swapchain, out SurfaceCapabilitiesKHR capabilities, out Extent2D extent)
    {
        CheckResult(KhrSurface.GetPhysicalDeviceSurfaceCapabilities(PhysicalDevice, swapchain.Surface, out capabilities),
            "vkGetPhysicalDeviceSurfaceCapabilitiesKHR");

        extent = capabilities.CurrentExtent;

        if (swapchain.RequestedWidth <= 0 || swapchain.RequestedHeight <= 0 ||
            capabilities.MaxImageExtent.Width == 0 || capabilities.MaxImageExtent.Height == 0)
        {
            return false;
        }

        if (extent.Width == uint.MaxValue)
        {
            extent = new Extent2D(
                Math.Clamp((uint)swapchain.RequestedWidth, capabilities.MinImageExtent.Width, capabilities.MaxImageExtent.Width),
                Math.Clamp((uint)swapchain.RequestedHeight, capabilities.MinImageExtent.Height, capabilities.MaxImageExtent.Height));
        }

        return extent.Width != 0 && extent.Height != 0;
    }

    internal static SurfaceFormatKHR SelectSurfaceFormat(ReadOnlySpan<SurfaceFormatKHR> formats, VkFormat requested)
    {
        if (formats.IsEmpty)
            throw new InvalidOperationException("The selected device exposes no formats for the window surface.");

        // Editor shaders already output display values. An sRGB attachment would encode them again.
        VkFormat alternate = requested switch
        {
            VkFormat.B8G8R8A8Unorm => VkFormat.R8G8B8A8Unorm,
            VkFormat.R8G8B8A8Unorm => VkFormat.B8G8R8A8Unorm,
            _ => requested
        };

        SurfaceFormatKHR? standard = null;
        SurfaceFormatKHR? fallback = null;

        foreach (var candidate in formats)
        {
            if (candidate.Format != requested && candidate.Format != alternate)
                continue;

            if (candidate.ColorSpace == ColorSpaceKHR.SpaceSrgbNonlinearKhr)
            {
                if (candidate.Format == requested)
                    return candidate;

                standard = candidate;
            }
            else if (fallback is null || candidate.Format == requested)
            {
                fallback = candidate;
            }
        }

        return standard ?? fallback ?? formats[0];
    }

    private SurfaceFormatKHR GetSurfaceFormat(SurfaceKHR surface, VkFormat requested)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            uint count = 0;
            CheckResult(KhrSurface.GetPhysicalDeviceSurfaceFormats(PhysicalDevice, surface, ref count, null), "vkGetPhysicalDeviceSurfaceFormatsKHR");
            var formats = new SurfaceFormatKHR[count];
            Result result;

            fixed (SurfaceFormatKHR* data = formats)
                result = KhrSurface.GetPhysicalDeviceSurfaceFormats(PhysicalDevice, surface, ref count, data);

            if (result == Result.Incomplete)
                continue;

            CheckResult(result, "vkGetPhysicalDeviceSurfaceFormatsKHR");

            if (count > formats.Length)
                continue;

            return SelectSurfaceFormat(formats.AsSpan(0, (int)count), requested);
        }

        throw new InvalidOperationException("The Vulkan surface format list kept changing during enumeration.");
    }

    private void CreateSwapchainResources(VkSwapchainRes swapchain, SwapchainKHR oldSwapchain, in SurfaceCapabilitiesKHR surfaceCaps, Extent2D extent)
    {
        var chosenFormat = GetSurfaceFormat(swapchain.Surface, VkMapping.ToVk(swapchain.ColorFormat));
        swapchain.SwapchainFormat = chosenFormat.Format;

        uint desiredImageCount = surfaceCaps.MinImageCount + 1;

        if (surfaceCaps.MaxImageCount > 0 && desiredImageCount > surfaceCaps.MaxImageCount)
            desiredImageCount = surfaceCaps.MaxImageCount;
        swapchain.Width  = (int)extent.Width;
        swapchain.Height = (int)extent.Height;

        // Wayland may withhold frame callbacks from hidden surfaces. Mailbox keeps presentation
        // synchronized with the compositor without waiting for the previous callback on the UI thread.
        var presentMode = PresentModeKHR.FifoKhr;

        if (!swapchain.VSync || _windowSystem == WindowSystem.Wayland)
        {
            uint presentModeCount = 0;
            CheckResult(KhrSurface.GetPhysicalDeviceSurfacePresentModes(PhysicalDevice, swapchain.Surface, ref presentModeCount, null), "vkGetPhysicalDeviceSurfacePresentModesKHR");
            var presentModes = new PresentModeKHR[presentModeCount];
            fixed (PresentModeKHR* pPresentModes = presentModes)
                CheckResult(KhrSurface.GetPhysicalDeviceSurfacePresentModes(PhysicalDevice, swapchain.Surface, ref presentModeCount, pPresentModes), "vkGetPhysicalDeviceSurfacePresentModesKHR");

            foreach (var mode in presentModes.AsSpan(0, (int)presentModeCount))
            {
                if (mode == PresentModeKHR.MailboxKhr)
                {
                    presentMode = mode;
                    break;
                }

                if (!swapchain.VSync && mode == PresentModeKHR.ImmediateKhr)
                    presentMode = mode;
            }
        }

        // Image usage: ColorAttachmentBit is always allowed; TransferDstBit is
        // only allowed if the surface advertises it (most do, but not all).
        var imageUsage = ImageUsageFlags.ColorAttachmentBit;
        if ((surfaceCaps.SupportedUsageFlags & ImageUsageFlags.TransferDstBit) != 0)
            imageUsage |= ImageUsageFlags.TransferDstBit;

        // Composite alpha: Opaque is the natural choice, but some compositors
        // only offer Inherit / PreMultiplied / PostMultiplied.
        var compositeAlpha = CompositeAlphaFlagsKHR.OpaqueBitKhr;
        if ((surfaceCaps.SupportedCompositeAlpha & CompositeAlphaFlagsKHR.OpaqueBitKhr) == 0)
        {
            if ((surfaceCaps.SupportedCompositeAlpha & CompositeAlphaFlagsKHR.InheritBitKhr) != 0)
                compositeAlpha = CompositeAlphaFlagsKHR.InheritBitKhr;
            else if ((surfaceCaps.SupportedCompositeAlpha & CompositeAlphaFlagsKHR.PreMultipliedBitKhr) != 0)
                compositeAlpha = CompositeAlphaFlagsKHR.PreMultipliedBitKhr;
            else if ((surfaceCaps.SupportedCompositeAlpha & CompositeAlphaFlagsKHR.PostMultipliedBitKhr) != 0)
                compositeAlpha = CompositeAlphaFlagsKHR.PostMultipliedBitKhr;
        }

        var swapchainCreateInfo = new SwapchainCreateInfoKHR
        {
            SType            = StructureType.SwapchainCreateInfoKhr,
            Surface          = swapchain.Surface,
            MinImageCount    = desiredImageCount,
            ImageFormat      = chosenFormat.Format,
            ImageColorSpace  = chosenFormat.ColorSpace,
            ImageExtent      = extent,
            ImageArrayLayers = 1,
            ImageUsage       = imageUsage,
            ImageSharingMode = SharingMode.Exclusive,
            PreTransform     = (surfaceCaps.SupportedTransforms & SurfaceTransformFlagsKHR.IdentityBitKhr) != 0
                               ? SurfaceTransformFlagsKHR.IdentityBitKhr
                               : surfaceCaps.CurrentTransform,
            CompositeAlpha   = compositeAlpha,
            PresentMode      = presentMode,
            Clipped          = true,
            OldSwapchain     = oldSwapchain,
        };
        DebugLog($"  attempting swapchain: minImg={desiredImageCount}, format={chosenFormat.Format}/{chosenFormat.ColorSpace}, " +
                 $"extent={extent.Width}x{extent.Height}, usage={imageUsage}, composite={compositeAlpha}, present={presentMode}");

        var swapchainResult = KhrSwapchain.CreateSwapchain(Device, in swapchainCreateInfo, null, out var created);
        if (swapchainResult != Result.Success)
        {
            DebugLog($"  swapchain failed: {swapchainResult}");
            DebugLog($"  surface caps: Min/Max={surfaceCaps.MinImageCount}/{surfaceCaps.MaxImageCount}, " +
                     $"SupportedUsage={surfaceCaps.SupportedUsageFlags}, SupportedComposite={surfaceCaps.SupportedCompositeAlpha}, " +
                     $"CurrentExtent={surfaceCaps.CurrentExtent.Width}x{surfaceCaps.CurrentExtent.Height}, " +
                     $"SupportedTransforms={surfaceCaps.SupportedTransforms}, CurrentTransform={surfaceCaps.CurrentTransform}");
            throw new InvalidOperationException(
                $"vkCreateSwapchainKHR failed: {swapchainResult}. " +
                $"Window=0x{swapchain.WindowHandle.ToInt64():X}, Format={chosenFormat.Format}, ColorSpace={chosenFormat.ColorSpace}, Extent={extent.Width}x{extent.Height}, " +
                $"MinImageCount={desiredImageCount}, ImageUsage={imageUsage}, CompositeAlpha={compositeAlpha}, PresentMode={presentMode}. " +
                $"Surface caps: Min/Max={surfaceCaps.MinImageCount}/{surfaceCaps.MaxImageCount}, " +
                $"SupportedUsage={surfaceCaps.SupportedUsageFlags}, SupportedComposite={surfaceCaps.SupportedCompositeAlpha}. " +
                $"Full negotiation log at: {System.IO.Path.Combine(System.IO.Path.GetTempPath(), "TombEditorVk.log")}");
        }
        swapchain.SwapchainHandle = created;
        SwapchainCreationCount++;
        DebugLog($"  swapchain OK: handle=0x{swapchain.SwapchainHandle.Handle:X}");

        // ---- Swapchain colour images + views. ----
        uint imageCount = 0;
        CheckResult(KhrSwapchain.GetSwapchainImages(Device, swapchain.SwapchainHandle, ref imageCount, null), "vkGetSwapchainImagesKHR");
        swapchain.ColorImages  = new Image[imageCount];
        swapchain.ColorViews   = new ImageView[imageCount];
        swapchain.ImageLayouts = new ImageLayout[imageCount];
        fixed (Image* pImages = swapchain.ColorImages)
            CheckResult(KhrSwapchain.GetSwapchainImages(Device, swapchain.SwapchainHandle, ref imageCount, pImages), "vkGetSwapchainImagesKHR");

        for (int i = 0; i < imageCount; i++)
        {
            var colorViewInfo = new ImageViewCreateInfo
            {
                SType    = StructureType.ImageViewCreateInfo,
                Image    = swapchain.ColorImages[i],
                ViewType = ImageViewType.Type2D,
                Format   = chosenFormat.Format,
                SubresourceRange = new ImageSubresourceRange
                {
                    AspectMask     = ImageAspectFlags.ColorBit,
                    BaseMipLevel   = 0, LevelCount = 1,
                    BaseArrayLayer = 0, LayerCount = 1,
                },
            };
            CheckResult(Api.CreateImageView(Device, in colorViewInfo, null, out swapchain.ColorViews[i]), "vkCreateImageView");
            swapchain.ImageLayouts[i] = ImageLayout.Undefined;
        }

        var depthFormatVk = AttachmentFormat(swapchain.DepthFormat);
        swapchain.Samples = swapchain.RequestedSamples;

        // A compositor can require a different color format from the offscreen targets.
        if (swapchain.Samples > 1)
        {
            var supported = AttachmentSamples(PhysicalDevice, chosenFormat.Format, ImageUsageFlags.ColorAttachmentBit) &
                            AttachmentSamples(PhysicalDevice, depthFormatVk, ImageUsageFlags.DepthStencilAttachmentBit);

            if ((supported & VkMapping.ToSampleCount(swapchain.Samples)) == 0)
                swapchain.Samples = 1;
        }

        try
        {
            CreateAttachments(swapchain, extent, depthFormatVk);
        }
        catch (InsufficientMemoryException) when (swapchain.Samples > 1)
        {
            // Keep the native swapchain and retry this extent without multisampling.
            ReleaseImage(swapchain.MsaaColor);
            ReleaseImage(swapchain.Depth);
            swapchain.Samples = 1;
            CreateAttachments(swapchain, extent, depthFormatVk);
        }

        // ---- Render pass + framebuffers. With resolveToSwapchain=true and
        // Samples > 1 the pass gains a resolve attachment (final layout
        // PRESENT_SRC_KHR); at Samples == 1 the colour attachment is the
        // present target itself. ----
        swapchain.RenderPass = GetOrCreateRenderPass(chosenFormat.Format, depthFormatVk, swapchain.Samples, resolveToSwapchain: true);

        swapchain.Framebuffers = new Framebuffer[imageCount];
        var attachments = stackalloc ImageView[3];

        for (int i = 0; i < imageCount; i++)
        {
            // Attachment order must match GetOrCreateRenderPass:
            //   MSAA -> [0] multisampled colour, [1] depth, [2] resolve (swapchain image)
            //   1x   -> [0] colour (swapchain image), [1] depth

            uint attachmentCount;
            if (swapchain.Samples > 1)
            {
                attachments[0]  = swapchain.MsaaColor.View;
                attachments[1]  = swapchain.Depth.View;
                attachments[2]  = swapchain.ColorViews[i];
                attachmentCount = 3;
            }
            else
            {
                attachments[0]  = swapchain.ColorViews[i];
                attachments[1]  = swapchain.Depth.View;
                attachmentCount = 2;
            }
            var framebufferInfo = new FramebufferCreateInfo
            {
                SType           = StructureType.FramebufferCreateInfo,
                RenderPass      = swapchain.RenderPass,
                AttachmentCount = attachmentCount,
                PAttachments    = attachments,
                Width           = extent.Width,
                Height          = extent.Height,
                Layers          = 1,
            };
            CheckResult(Api.CreateFramebuffer(Device, in framebufferInfo, null, out swapchain.Framebuffers[i]), "vkCreateFramebuffer");
        }

        // One "render finished" semaphore per swapchain image (see
        // VkSwapchainRes). Recreated alongside the images on every resize.
        swapchain.RenderFinishedSemaphores = new Semaphore[imageCount];
        var semaphoreInfo = new SemaphoreCreateInfo { SType = StructureType.SemaphoreCreateInfo };
        for (int i = 0; i < imageCount; i++)
            CheckResult(Api.CreateSemaphore(Device, in semaphoreInfo, null, out swapchain.RenderFinishedSemaphores[i]), "vkCreateSemaphore");

        // A draw callback can fail after acquisition. Another viewport must still be able to acquire independently.
        CheckResult(Api.CreateSemaphore(Device, in semaphoreInfo, null, out swapchain.ImageAvailable), "vkCreateSemaphore");
    }

    private void CreateAttachments(VkSwapchainRes swapchain, Extent2D extent, Silk.NET.Vulkan.Format depthFormat)
    {
        var info = new ImageCreateInfo
        {
            SType = StructureType.ImageCreateInfo,
            ImageType = ImageType.Type2D,
            Format = depthFormat,
            Extent = new Extent3D(extent.Width, extent.Height, 1),
            MipLevels = 1,
            ArrayLayers = 1,
            Samples = VkMapping.ToSampleCount(swapchain.Samples),
            Tiling = ImageTiling.Optimal,
            Usage = ImageUsageFlags.DepthStencilAttachmentBit,
            SharingMode = SharingMode.Exclusive,
            InitialLayout = ImageLayout.Undefined
        };
        AllocateImage(swapchain.Depth, info, VkMapping.AspectOf(swapchain.DepthFormat), TextureKind.Texture2D);

        if (swapchain.Samples == 1)
            return;

        info.Format = swapchain.SwapchainFormat;
        info.Usage = ImageUsageFlags.ColorAttachmentBit;
        AllocateImage(swapchain.MsaaColor, info, ImageAspectFlags.ColorBit, TextureKind.Texture2D);
    }

    public void ResizeSwapchain(SwapchainHandle handle, int width, int height)
    {
        if (_disposed || !Swapchains.TryGetValue(handle.Id, out var swapchain))
            return;

        swapchain.RequestedWidth = width;
        swapchain.RequestedHeight = height;
        swapchain.ResizePending = true;
    }

    private VkSwapchainRes RebuildSwapchain(SwapchainHandle handle, VkSwapchainRes previous)
    {
        if (!TryGetExtent(previous, out var capabilities, out var extent))
            return previous;

        // A layout change may leave the native extent unchanged. Driver requests still require a rebuild.
        if (!previous.NeedsRebuild && previous.Width == extent.Width && previous.Height == extent.Height)
        {
            previous.ResizePending = false;
            return previous;
        }

        var next = new VkSwapchainRes
        {
            Surface = previous.Surface,
            ColorFormat = previous.ColorFormat,
            DepthFormat = previous.DepthFormat,
            RequestedSamples = previous.RequestedSamples,
            VSync = previous.VSync,
            WindowHandle = previous.WindowHandle,
            RequestedWidth = previous.RequestedWidth,
            RequestedHeight = previous.RequestedHeight
        };

        // A failed upload must stop the drawing here; the wait alone would drop it.
        FlushUploads();
        WaitIdle();

        try
        {
            CreateSwapchainResources(next, previous.SwapchainHandle, capabilities, extent);
        }
        catch
        {
            next.Surface = default;
            DestroySwapchainInternal(next);
            throw;
        }

        previous.Surface = default;
        DestroySwapchainViews(previous);

        if (previous.SwapchainHandle.Handle != 0)
            KhrSwapchain.DestroySwapchain(Device, previous.SwapchainHandle, null);

        Swapchains[handle.Id] = next;
        return next;
    }

    internal VkSwapchainRes? Acquire(SwapchainHandle handle)
    {
        var swapchain = Swapchains[handle.Id];

        // Limit retries when the native window keeps changing size during acquisition.
        for (int attempt = 0; attempt < 2; attempt++)
        {
            if (swapchain.NeedsRebuild || swapchain.ResizePending)
            {
                swapchain = RebuildSwapchain(handle, swapchain);

                if (swapchain.NeedsRebuild || swapchain.ResizePending)
                    return null;
            }

            if (swapchain.ImageAcquired)
                return swapchain;

            // A hidden surface may stop releasing images. Let the host retry without blocking other viewports.
            const ulong acquireTimeoutNanoseconds = 50_000_000;
            uint index = 0;
            var result = KhrSwapchain.AcquireNextImage(Device, swapchain.SwapchainHandle, acquireTimeoutNanoseconds,
                swapchain.ImageAvailable, default, &index);

            if (result is Result.Timeout or Result.NotReady)
                return null;

            if (result == Result.ErrorOutOfDateKhr)
            {
                swapchain.NeedsRebuild = true;
                continue;
            }

            if (result == Result.SuboptimalKhr)
                swapchain.NeedsRebuild = true;
            else
                CheckResult(result, "vkAcquireNextImageKHR");

            swapchain.CurrentImageIndex = index;
            swapchain.ImageAcquired = true;
            return swapchain;
        }

        return null;
    }
    public void Destroy(SwapchainHandle handle)
    {
        if (Swapchains.Remove(handle.Id, out var swapchain))
            DestroySwapchainInternal(swapchain);
    }

    internal void DestroySwapchainInternal(VkSwapchainRes swapchain)
    {
        WaitIdle();
        DestroySwapchainViews(swapchain);
        if (swapchain.SwapchainHandle.Handle != 0)
            KhrSwapchain.DestroySwapchain(Device, swapchain.SwapchainHandle, null);
        if (swapchain.Surface.Handle != 0)
            KhrSurface.DestroySurface(Instance, swapchain.Surface, null);
    }

    // Destroys every per-image / per-extent object so the swapchain can be
    // recreated at a new size (or fully torn down).
    private void DestroySwapchainViews(VkSwapchainRes swapchain)
    {
        if (swapchain.ImageAvailable.Handle != 0)
            Api.DestroySemaphore(Device, swapchain.ImageAvailable, null);

        if (swapchain.RenderFinishedSemaphores != null)
            foreach (var semaphore in swapchain.RenderFinishedSemaphores)
                if (semaphore.Handle != 0) Api.DestroySemaphore(Device, semaphore, null);

        if (swapchain.Framebuffers != null)
            foreach (var framebuffer in swapchain.Framebuffers)
                if (framebuffer.Handle != 0) Api.DestroyFramebuffer(Device, framebuffer, null);

        ReleaseImage(swapchain.Depth);
        ReleaseImage(swapchain.MsaaColor);

        if (swapchain.ColorViews != null)
            foreach (var colorView in swapchain.ColorViews)
                if (colorView.Handle != 0) Api.DestroyImageView(Device, colorView, null);
    }

    [System.Diagnostics.Conditional("DEBUG")]
    internal static void DebugLog(string message) => System.Diagnostics.Debug.WriteLine(message);
}
