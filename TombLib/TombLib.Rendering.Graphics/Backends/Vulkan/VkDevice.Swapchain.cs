using System;
using Silk.NET.Core;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;
using TombLib.Rendering.Graphics.Rhi;
using RhiFormat = TombLib.Rendering.Graphics.Rhi.Format;
using SwapchainDesc = TombLib.Rendering.Graphics.Rhi.SwapchainDesc;

namespace TombLib.Rendering.Graphics.Backends.Vulkan;

// Swapchain management for the Vulkan backend: the native surface, the
// swapchain images and views, the depth attachment and (for MSAA) the
// off-screen multisampled colour target, plus the framebuffers.
public unsafe sealed partial class VkDevice
{
    public SwapchainHandle CreateSwapchain(in SwapchainDesc desc)
    {
        var surface = CreateSurface(desc);

        var swapchain = new VkSwapchainRes
        {
            Surface     = surface,
            ColorFormat = desc.ColorFormat,
            DepthFormat = desc.DepthFormat,
            Samples     = desc.Samples > 1 ? SampleCount : 1,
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

            CreateSwapchainResources(swapchain, default);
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

    private void CreateSwapchainResources(VkSwapchainRes swapchain, SwapchainKHR oldSwapchain)
    {
        // ---- Surface format: prefer the requested ColorFormat, else fall
        // back to the surface's first supported format. ----
        uint formatCount = 0;
        CheckResult(KhrSurface.GetPhysicalDeviceSurfaceFormats(PhysicalDevice, swapchain.Surface, ref formatCount, null), "vkGetPhysicalDeviceSurfaceFormatsKHR");

        if (formatCount == 0)
            throw new InvalidOperationException("The selected device exposes no formats for the window surface.");

        var formats = new SurfaceFormatKHR[formatCount];
        fixed (SurfaceFormatKHR* pFormats = formats)
            CheckResult(KhrSurface.GetPhysicalDeviceSurfaceFormats(PhysicalDevice, swapchain.Surface, ref formatCount, pFormats), "vkGetPhysicalDeviceSurfaceFormatsKHR");

        var preferredFormat = VkMapping.ToVk(swapchain.ColorFormat);
        SurfaceFormatKHR chosenFormat = formats[0];
        for (int i = 0; i < formats.Length; i++)
            if (formats[i].Format == preferredFormat) { chosenFormat = formats[i]; break; }
        swapchain.SwapchainFormat = chosenFormat.Format;

        // ---- Surface capabilities: extent, image count, transform. ----
        CheckResult(KhrSurface.GetPhysicalDeviceSurfaceCapabilities(PhysicalDevice, swapchain.Surface, out var surfaceCaps),
            "vkGetPhysicalDeviceSurfaceCapabilitiesKHR");

        if (swapchain.RequestedWidth <= 0 || swapchain.RequestedHeight <= 0 ||
            surfaceCaps.CurrentExtent.Width == 0 || surfaceCaps.CurrentExtent.Height == 0 ||
            surfaceCaps.MaxImageExtent.Width == 0 || surfaceCaps.MaxImageExtent.Height == 0)
        {
            swapchain.NeedsRebuild = true;
            return;
        }

        uint desiredImageCount = surfaceCaps.MinImageCount + 1;
        if (surfaceCaps.MaxImageCount > 0 && desiredImageCount > surfaceCaps.MaxImageCount)
            desiredImageCount = surfaceCaps.MaxImageCount;
        var extent = surfaceCaps.CurrentExtent.Width != uint.MaxValue
                     ? surfaceCaps.CurrentExtent
                     : new Extent2D(
                         (uint)Math.Clamp(swapchain.RequestedWidth,  (int)surfaceCaps.MinImageExtent.Width,  (int)surfaceCaps.MaxImageExtent.Width),
                         (uint)Math.Clamp(swapchain.RequestedHeight, (int)surfaceCaps.MinImageExtent.Height, (int)surfaceCaps.MaxImageExtent.Height));
        swapchain.Width  = (int)extent.Width;
        swapchain.Height = (int)extent.Height;

        // ---- Present mode: FIFO is always supported; MAILBOX / IMMEDIATE
        // (vsync off) only sometimes -- fall back to FIFO if missing so the
        // editor still runs on a tearing-conservative driver. ----
        var presentMode = PresentModeKHR.FifoKhr;
        if (!swapchain.VSync)
        {
            uint presentModeCount = 0;
            CheckResult(KhrSurface.GetPhysicalDeviceSurfacePresentModes(PhysicalDevice, swapchain.Surface, ref presentModeCount, null), "vkGetPhysicalDeviceSurfacePresentModesKHR");
            var presentModes = new PresentModeKHR[presentModeCount];
            fixed (PresentModeKHR* pPresentModes = presentModes)
                CheckResult(KhrSurface.GetPhysicalDeviceSurfacePresentModes(PhysicalDevice, swapchain.Surface, ref presentModeCount, pPresentModes), "vkGetPhysicalDeviceSurfacePresentModesKHR");

            for (int i = 0; i < presentModes.Length; i++)
                if (presentModes[i] == PresentModeKHR.MailboxKhr) { presentMode = PresentModeKHR.MailboxKhr; break; }
            if (presentMode == PresentModeKHR.FifoKhr)
                for (int i = 0; i < presentModes.Length; i++)
                    if (presentModes[i] == PresentModeKHR.ImmediateKhr) { presentMode = PresentModeKHR.ImmediateKhr; break; }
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

        // ---- Depth image + view (multisampled when Samples > 1). ----
        var depthFormatVk = AttachmentFormat(swapchain.DepthFormat);
        swapchain.DepthFormatVk = depthFormatVk;
        var depthImageInfo = new ImageCreateInfo
        {
            SType         = StructureType.ImageCreateInfo,
            ImageType     = ImageType.Type2D,
            Format        = depthFormatVk,
            Extent        = new Extent3D(extent.Width, extent.Height, 1),
            MipLevels     = 1,
            ArrayLayers   = 1,
            Samples       = VkMapping.ToSampleCount(swapchain.Samples),
            Tiling        = ImageTiling.Optimal,
            Usage         = ImageUsageFlags.DepthStencilAttachmentBit,
            SharingMode   = SharingMode.Exclusive,
            InitialLayout = ImageLayout.Undefined,
        };
        CheckResult(Api.CreateImage(Device, in depthImageInfo, null, out swapchain.DepthImage), "vkCreateImage");
        Api.GetImageMemoryRequirements(Device, swapchain.DepthImage, out var depthMemReq);
        swapchain.DepthMemory = AllocMemory(depthMemReq.Size, depthMemReq.MemoryTypeBits, MemoryPropertyFlags.DeviceLocalBit);
        CheckResult(Api.BindImageMemory(Device, swapchain.DepthImage, swapchain.DepthMemory, 0), "vkBindImageMemory");

        var depthViewInfo = new ImageViewCreateInfo
        {
            SType    = StructureType.ImageViewCreateInfo,
            Image    = swapchain.DepthImage,
            ViewType = ImageViewType.Type2D,
            Format   = depthFormatVk,
            SubresourceRange = new ImageSubresourceRange
            {
                AspectMask = ImageAspectFlags.DepthBit |
                             (swapchain.DepthFormat == RhiFormat.D24_UNorm_S8_UInt ? ImageAspectFlags.StencilBit : 0),
                BaseMipLevel   = 0, LevelCount = 1,
                BaseArrayLayer = 0, LayerCount = 1,
            },
        };
        CheckResult(Api.CreateImageView(Device, in depthViewInfo, null, out swapchain.DepthView), "vkCreateImageView");

        // ---- Off-screen multisampled colour target. Rendering is
        // multisampled into this image; the render pass resolves it into the
        // single-sample swapchain image at the end of the pass. ----
        if (swapchain.Samples > 1)
        {
            var msaaImageInfo = new ImageCreateInfo
            {
                SType         = StructureType.ImageCreateInfo,
                ImageType     = ImageType.Type2D,
                Format        = chosenFormat.Format,
                Extent        = new Extent3D(extent.Width, extent.Height, 1),
                MipLevels     = 1,
                ArrayLayers   = 1,
                Samples       = VkMapping.ToSampleCount(swapchain.Samples),
                Tiling        = ImageTiling.Optimal,
                Usage         = ImageUsageFlags.ColorAttachmentBit,
                SharingMode   = SharingMode.Exclusive,
                InitialLayout = ImageLayout.Undefined,
            };
            CheckResult(Api.CreateImage(Device, in msaaImageInfo, null, out swapchain.MsaaColorImage), "vkCreateImage");
            Api.GetImageMemoryRequirements(Device, swapchain.MsaaColorImage, out var msaaMemReq);
            swapchain.MsaaColorMemory = AllocMemory(msaaMemReq.Size, msaaMemReq.MemoryTypeBits, MemoryPropertyFlags.DeviceLocalBit);
            CheckResult(Api.BindImageMemory(Device, swapchain.MsaaColorImage, swapchain.MsaaColorMemory, 0), "vkBindImageMemory");

            var msaaViewInfo = new ImageViewCreateInfo
            {
                SType    = StructureType.ImageViewCreateInfo,
                Image    = swapchain.MsaaColorImage,
                ViewType = ImageViewType.Type2D,
                Format   = chosenFormat.Format,
                SubresourceRange = new ImageSubresourceRange
                {
                    AspectMask     = ImageAspectFlags.ColorBit,
                    BaseMipLevel   = 0, LevelCount = 1,
                    BaseArrayLayer = 0, LayerCount = 1,
                },
            };
            CheckResult(Api.CreateImageView(Device, in msaaViewInfo, null, out swapchain.MsaaColorView), "vkCreateImageView");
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
                attachments[0]  = swapchain.MsaaColorView;
                attachments[1]  = swapchain.DepthView;
                attachments[2]  = swapchain.ColorViews[i];
                attachmentCount = 3;
            }
            else
            {
                attachments[0]  = swapchain.ColorViews[i];
                attachments[1]  = swapchain.DepthView;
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

    public void ResizeSwapchain(SwapchainHandle handle, int width, int height)
    {
        if (_disposed || !Swapchains.TryGetValue(handle.Id, out var swapchain))
            return;

        swapchain.RequestedWidth = width;
        swapchain.RequestedHeight = height;
        swapchain.NeedsRebuild = true;
    }

    private VkSwapchainRes RebuildSwapchain(SwapchainHandle handle, VkSwapchainRes previous)
    {
        var next = new VkSwapchainRes
        {
            Surface = previous.Surface,
            ColorFormat = previous.ColorFormat,
            DepthFormat = previous.DepthFormat,
            Samples = previous.Samples,
            VSync = previous.VSync,
            WindowHandle = previous.WindowHandle,
            RequestedWidth = previous.RequestedWidth,
            RequestedHeight = previous.RequestedHeight
        };

        WaitIdle();

        try
        {
            CreateSwapchainResources(next, previous.SwapchainHandle);
        }
        catch
        {
            next.Surface = default;
            DestroySwapchainInternal(next);
            throw;
        }

        if (next.NeedsRebuild)
            return previous;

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
            if (swapchain.NeedsRebuild)
            {
                swapchain = RebuildSwapchain(handle, swapchain);

                if (swapchain.NeedsRebuild)
                    return null;
            }

            if (swapchain.ImageAcquired)
                return swapchain;

            uint index = 0;
            var result = KhrSwapchain.AcquireNextImage(Device, swapchain.SwapchainHandle, ulong.MaxValue,
                swapchain.ImageAvailable, default, &index);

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

        if (swapchain.DepthView.Handle   != 0) Api.DestroyImageView(Device, swapchain.DepthView,   null);
        if (swapchain.DepthImage.Handle  != 0) Api.DestroyImage(Device, swapchain.DepthImage,      null);
        if (swapchain.DepthMemory.Handle != 0) Api.FreeMemory(Device, swapchain.DepthMemory,       null);

        if (swapchain.MsaaColorView.Handle   != 0) Api.DestroyImageView(Device, swapchain.MsaaColorView,  null);
        if (swapchain.MsaaColorImage.Handle  != 0) Api.DestroyImage(Device, swapchain.MsaaColorImage,     null);
        if (swapchain.MsaaColorMemory.Handle != 0) Api.FreeMemory(Device, swapchain.MsaaColorMemory,      null);

        if (swapchain.ColorViews != null)
            foreach (var colorView in swapchain.ColorViews)
                if (colorView.Handle != 0) Api.DestroyImageView(Device, colorView, null);
    }

    [System.Diagnostics.Conditional("DEBUG")]
    internal static void DebugLog(string message) => System.Diagnostics.Debug.WriteLine(message);
}
