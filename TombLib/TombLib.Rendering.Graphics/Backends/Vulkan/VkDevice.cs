using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Silk.NET.Vulkan;
using Silk.NET.Vulkan.Extensions.KHR;
using TombLib.Rendering.Graphics.Rhi;
using VkFormat    = Silk.NET.Vulkan.Format;
using VkBuffer    = Silk.NET.Vulkan.Buffer;
using BufferDesc  = TombLib.Rendering.Graphics.Rhi.BufferDesc;
using TextureDesc = TombLib.Rendering.Graphics.Rhi.TextureDesc;
using SamplerDesc = TombLib.Rendering.Graphics.Rhi.SamplerDesc;

namespace TombLib.Rendering.Graphics.Backends.Vulkan;

/// <summary>
/// Native Vulkan backend for <see cref="IRhiDevice"/>. Single-threaded:
/// assumes all calls come from the same rendering thread.
///
/// <para>Design notes (kept deliberately simple -- see Dx11Device for the
/// reference implementation):
///   - One frame in flight. The CPU waits on the previous frame's fence
///     before recording the next, so there's no need for per-frame command
///     pools / descriptor pools / per-resource staging-buffer rings.
///   - Per-resource memory allocations (vkAllocateMemory / vkBindBufferMemory).
///     Not optimal vs a VMA-style sub-allocator, but the editor allocates a
///     few hundred buffers / textures total -- well under the typical Vulkan
///     allocation limit (4096).
///   - One device-shared descriptor-set layout sized to RhiLimits. Every
///     pipeline shares it; SetBindings allocates a fresh descriptor set from
///     the per-frame transient pool (reset at frame start).
///   - Push-constant block: 128 bytes at the VS + FS stages.</para>
///
/// <para>Split across partial files by concern:
///   VkDevice.cs           -- device, resources (buffers / textures / samplers).
///   VkDevice.Pipeline.cs  -- pipelines and render passes.
///   VkDevice.Swapchain.cs -- surface and swapchain.</para>
/// </summary>
public unsafe sealed partial class VkDevice : IRhiDevice
{
    internal readonly Vk        Api;
    internal Instance           Instance;
    internal PhysicalDevice     PhysicalDevice;
    internal Device             Device;
    internal uint               GraphicsQueueFamily;
    internal Queue              GraphicsQueue;

    private KhrSurface? _surfaceApi;
    private KhrSwapchain? _swapchainApi;
    private KhrSurface KhrSurface => _surfaceApi ?? throw new NotSupportedException("Surface support is disabled.");
    private KhrSwapchain KhrSwapchain => _swapchainApi ?? throw new NotSupportedException("Presentation support is disabled.");
    private bool PresentationEnabled => _windowSystem != WindowSystem.Headless;
    private bool UsePortability => _windowSystem == WindowSystem.Metal || OperatingSystem.IsMacOS();
    internal Silk.NET.Vulkan.Extensions.EXT.ExtDebugUtils? DebugUtils;
    internal DebugUtilsMessengerEXT DebugMessenger;
    // Hold the callback delegate so the GC doesn't collect it while Vulkan
    // still holds the function pointer.
    internal DebugUtilsMessengerCallbackFunctionEXT? DebugCallback;

    // Device capabilities cached after device creation -- used by every
    // FindMemoryType call and the Capabilities query.
    internal PhysicalDeviceMemoryProperties MemoryProperties;
    internal PhysicalDeviceLimits           Limits;
    internal PhysicalDeviceFeatures         Features;

    // Shared descriptor / pipeline layout. All RHI pipelines use this single
    // descriptor model:
    //   set 0:
    //     b0..b3   : MaxConstantBuffers uniform buffers  (VS + FS)
    //     t0..t7   : MaxTextureBindings sampled images   (VS + FS)
    //     s0..s3   : MaxSamplerBindings samplers         (VS + FS)
    //     ssbo0..1 : MaxStorageBuffers storage buffers   (VS + FS)
    //   push constants: 128 bytes at offset 0, stages = VS | FS
    internal DescriptorSetLayout SharedDescLayout;
    internal PipelineLayout      SharedPipelineLayout;

    // Per-frame resources. With one frame in flight there's just one of each.
    internal CommandPool    GraphicsPool;
    internal CommandBuffer  FrameCmd;
    internal Fence          FrameFence;

    private const int SetsPerPool = 1024;
    private readonly List<DescriptorPool> _descriptorPools = [];
    private int _descriptorSetCount;
    internal readonly Dictionary<VkCommandList.DescriptorKey, DescriptorSet> FrameDescriptors = [];

    internal bool           FrameRecording;   // true between BeginCommandList and Submit

    public int SampleCount { get; private set; }
    private const ImageUsageFlags TextureTransfers = ImageUsageFlags.TransferSrcBit | ImageUsageFlags.TransferDstBit;
    private VkFormat _depthStencilFormat;

    private VkFormat AttachmentFormat(Rhi.Format format)
        => format == Rhi.Format.D24_UNorm_S8_UInt ? _depthStencilFormat : VkMapping.ToVk(format);
    // Resource pools (handle id -> resource).
    private uint _nextHandle = 1;
    internal readonly Dictionary<uint, VkBufferRes>    Buffers    = new();
    internal readonly Dictionary<uint, VkTextureRes>   Textures   = new();
    internal readonly Dictionary<uint, VkSamplerRes>   Samplers   = new();
    internal readonly Dictionary<uint, VkPipelineRes>  Pipelines  = new();
    internal readonly Dictionary<uint, VkSwapchainRes> Swapchains = new();

    public RhiCapabilities Capabilities { get; }
    public string? AdapterName { get; private set; }

    public VkDevice(WindowSystem windowSystem)
    {
        ValidateWindowSystem(windowSystem);
        _windowSystem = windowSystem;
        Api = Vk.GetApi();

        try
        {
            CreateInstance();
            PickPhysicalDevice();
            CreateLogicalDevice();

            var cacheInfo = new PipelineCacheCreateInfo { SType = StructureType.PipelineCacheCreateInfo };
            CheckResult(Api.CreatePipelineCache(Device, in cacheInfo, null, out _pipelineCache), "vkCreatePipelineCache");

            CreateSharedDescriptorLayout();
            CreateFrameResources();
        }
        catch
        {
            Dispose();
            throw;
        }

        Capabilities = new RhiCapabilities(
            backend:        RhiBackendKind.Vulkan,
            instanced:      true,
            structured:     true,
            nativePush:     true,
            anisotropy:     Features.SamplerAnisotropy,
            debugMarkers:   true,
            maxTexSize:     (int)Limits.MaxImageDimension2D,
            maxArrayLayers: (int)Limits.MaxImageArrayLayers,
            mappedVertexWrites: true,
            wireframe:      Features.FillModeNonSolid);
    }

    // =============================================================== Instance

    private void CreateInstance()
    {
        var appInfo = new ApplicationInfo
        {
            SType              = StructureType.ApplicationInfo,
            PApplicationName   = (byte*)Marshal.StringToHGlobalAnsi("TombEditor"),
            ApplicationVersion = 1,
            PEngineName        = (byte*)Marshal.StringToHGlobalAnsi("TombEditor"),
            EngineVersion      = 1,
            ApiVersion         = Vk.Version11,
        };

        bool wantValidation = Environment.GetEnvironmentVariable("TOMBEDITOR_VK_VALIDATION") == "1"
                              && IsLayerAvailable("VK_LAYER_KHRONOS_validation");

        var extensions = new List<string>();

        if (PresentationEnabled)
        {
            extensions.Add(KhrSurface.ExtensionName);
            extensions.Add(SurfaceExtension);
        }

        if (UsePortability)
            extensions.Add("VK_KHR_portability_enumeration");
        if (wantValidation) extensions.Add("VK_EXT_debug_utils");

        var layers = new List<string>();
        if (wantValidation) layers.Add("VK_LAYER_KHRONOS_validation");
        DebugLog($"VkDevice init: validation={(wantValidation ? "ON" : "off")}, " +
                 $"layers={layers.Count}, extensions={extensions.Count}");

        var extensionPtrs = new byte*[extensions.Count];
        var layerPtrs     = new byte*[layers.Count];
        try
        {
            for (int i = 0; i < extensions.Count; i++)
                extensionPtrs[i] = (byte*)Marshal.StringToHGlobalAnsi(extensions[i]);
            for (int i = 0; i < layers.Count; i++)
                layerPtrs[i] = (byte*)Marshal.StringToHGlobalAnsi(layers[i]);

            fixed (byte** ppExtensions = extensionPtrs)
            fixed (byte** ppLayers     = layerPtrs)
            {
                var instanceInfo = new InstanceCreateInfo
                {
                    SType                   = StructureType.InstanceCreateInfo,
                    Flags = UsePortability ? InstanceCreateFlags.EnumeratePortabilityBitKhr : 0,
                    PApplicationInfo        = &appInfo,
                    EnabledExtensionCount   = (uint)extensions.Count,
                    PpEnabledExtensionNames = ppExtensions,
                    EnabledLayerCount       = (uint)layers.Count,
                    PpEnabledLayerNames     = ppLayers,
                };
                CheckResult(Api.CreateInstance(in instanceInfo, null, out var instance), "vkCreateInstance");
                Instance = instance;
            }
        }
        finally
        {
            for (int i = 0; i < extensionPtrs.Length; i++)
                if (extensionPtrs[i] != null) Marshal.FreeHGlobal((IntPtr)extensionPtrs[i]);
            for (int i = 0; i < layerPtrs.Length; i++)
                if (layerPtrs[i] != null) Marshal.FreeHGlobal((IntPtr)layerPtrs[i]);
            Marshal.FreeHGlobal((IntPtr)appInfo.PApplicationName);
            Marshal.FreeHGlobal((IntPtr)appInfo.PEngineName);
        }

        if (PresentationEnabled && !Api.TryGetInstanceExtension(Instance, out _surfaceApi))
            throw new InvalidOperationException("VK_KHR_surface not present on instance");


        // Wire the debug-utils messenger so validation messages land in our
        // log file alongside the surface / swapchain trace. Without this,
        // validation output goes to the OutputDebugString channel and never
        // reaches the user.
        if (wantValidation &&
            Api.TryGetInstanceExtension(Instance, out Silk.NET.Vulkan.Extensions.EXT.ExtDebugUtils debugUtils))
        {
            DebugUtils    = debugUtils;
            DebugCallback = DebugMessageCallback;
            var messengerInfo = new DebugUtilsMessengerCreateInfoEXT
            {
                SType           = StructureType.DebugUtilsMessengerCreateInfoExt,
                MessageSeverity = DebugUtilsMessageSeverityFlagsEXT.WarningBitExt
                                | DebugUtilsMessageSeverityFlagsEXT.ErrorBitExt
                                | DebugUtilsMessageSeverityFlagsEXT.InfoBitExt,
                MessageType     = DebugUtilsMessageTypeFlagsEXT.GeneralBitExt
                                | DebugUtilsMessageTypeFlagsEXT.ValidationBitExt
                                | DebugUtilsMessageTypeFlagsEXT.PerformanceBitExt,
                PfnUserCallback = new PfnDebugUtilsMessengerCallbackEXT(DebugCallback),
            };
            CheckResult(DebugUtils.CreateDebugUtilsMessenger(Instance, in messengerInfo, null, out var messenger), "vkCreateDebugUtilsMessengerEXT");
            DebugMessenger = messenger;
            DebugLog("VkDevice debug messenger attached");
        }
    }

    private int _validationErrorCount;

    /// <summary>Number of errors reported by the Vulkan debug messenger, including during teardown.</summary>
    public int ValidationErrorCount => System.Threading.Volatile.Read(ref _validationErrorCount);

    public bool ValidationEnabled => DebugCallback is not null;

    private uint DebugMessageCallback(
        DebugUtilsMessageSeverityFlagsEXT severity,
        DebugUtilsMessageTypeFlagsEXT type,
        DebugUtilsMessengerCallbackDataEXT* data,
        void* userData)
    {
        if ((severity & DebugUtilsMessageSeverityFlagsEXT.ErrorBitExt) != 0)
            System.Threading.Interlocked.Increment(ref _validationErrorCount);

        string message = data != null && data->PMessage != null
                         ? Marshal.PtrToStringAnsi((IntPtr)data->PMessage) ?? "(no message)"
                         : "(no data)";
        System.Diagnostics.Trace.WriteLine($"VK [{severity}] {message}");
        return 0u; // VK_FALSE: don't abort the call
    }

    private bool IsLayerAvailable(string name)
    {
        uint count = 0;
        Api.EnumerateInstanceLayerProperties(ref count, null);
        if (count == 0)
            return false;

        var layerProperties = new LayerProperties[count];
        fixed (LayerProperties* pLayerProperties = layerProperties)
            Api.EnumerateInstanceLayerProperties(ref count, pLayerProperties);

        for (int i = 0; i < layerProperties.Length; i++)
        {
            fixed (byte* pName = layerProperties[i].LayerName)
            {
                string layerName = Marshal.PtrToStringAnsi((IntPtr)pName) ?? "";
                if (layerName == name)
                    return true;
            }
        }
        return false;
    }

    // ============================================ Physical / logical device

    private ReadOnlySpan<PhysicalDevice> EnumeratePhysicalDevices()
    {
        // The adapter list can change between the count and handle queries.
        for (int attempt = 0; attempt < 4; attempt++)
        {
            uint count = 0;
            CheckResult(Api.EnumeratePhysicalDevices(Instance, ref count, null), "vkEnumeratePhysicalDevices");

            if (count == 0)
                throw new InvalidOperationException("No Vulkan physical devices.");

            var devices = new PhysicalDevice[count];
            Result result;

            fixed (PhysicalDevice* handles = devices)
                result = Api.EnumeratePhysicalDevices(Instance, ref count, handles);

            if (result == Result.Incomplete)
                continue;

            CheckResult(result, "vkEnumeratePhysicalDevices");
            return devices.AsSpan(0, (int)count);
        }

        throw new InvalidOperationException("The Vulkan device list kept changing during enumeration.");
    }

    private void PickPhysicalDevice()
    {
        var devices = EnumeratePhysicalDevices();
        PhysicalDevice best = default;
        int bestScore = -1;
        for (int i = 0; i < devices.Length; i++)
        {
            var candidate = devices[i];
            Api.GetPhysicalDeviceProperties(candidate, out var properties);
            if (properties.ApiVersion < Vk.Version11 || !HasGraphicsQueue(candidate))
                continue;
            if (PresentationEnabled && !HasExtension(candidate, "VK_KHR_swapchain"))
                continue;
            int score = properties.DeviceType switch
            {
                PhysicalDeviceType.DiscreteGpu   => 1000,
                PhysicalDeviceType.IntegratedGpu => 500,
                PhysicalDeviceType.VirtualGpu    => 100,
                _                                => 10,
            };

            if (score <= bestScore || !TrySelectAttachments(candidate, properties.Limits, out var depth, out int samples))
                continue;

            best = candidate;
            bestScore = score;
            _depthStencilFormat = depth;
            SampleCount = samples;
        }
        if (bestScore < 0)
            throw new InvalidOperationException("No Vulkan 1.1 or newer graphics device supports the requested configuration.");

        PhysicalDevice = best;
        Api.GetPhysicalDeviceMemoryProperties(PhysicalDevice, out MemoryProperties);
        Api.GetPhysicalDeviceProperties(PhysicalDevice, out var deviceProperties);
        AdapterName = Marshal.PtrToStringUTF8((IntPtr)deviceProperties.DeviceName);
        System.Diagnostics.Trace.WriteLine($"Vulkan selected {AdapterName} ({deviceProperties.DeviceType}) from {devices.Length} adapters.");
        Limits = deviceProperties.Limits;
        Api.GetPhysicalDeviceFeatures(PhysicalDevice, out Features);
    }

    private bool TrySelectAttachments(PhysicalDevice device, in PhysicalDeviceLimits limits, out VkFormat depth, out int samples)
    {
        depth = VkFormat.Undefined;
        samples = 1;

        var supported = limits.FramebufferColorSampleCounts & limits.FramebufferDepthSampleCounts & limits.FramebufferStencilSampleCounts;
        supported &= AttachmentSamples(device, VkFormat.B8G8R8A8Unorm, ImageUsageFlags.ColorAttachmentBit | TextureTransfers);

        if ((supported & SampleCountFlags.Count1Bit) == 0)
            return false;

        // Some Metal devices only support packed depth/stencil with a 32-bit depth component.
        ReadOnlySpan<VkFormat> formats = [VkFormat.D24UnormS8Uint, VkFormat.D32SfloatS8Uint];

        foreach (var format in formats)
        {
            var common = supported & AttachmentSamples(device, format, ImageUsageFlags.DepthStencilAttachmentBit | TextureTransfers);

            if ((common & SampleCountFlags.Count1Bit) == 0)
                continue;

            if ((common & SampleCountFlags.Count4Bit) != 0)
            {
                depth = format;
                samples = 4;
                return true;
            }

            if (depth == VkFormat.Undefined)
                depth = format;
        }

        return depth != VkFormat.Undefined;
    }

    private SampleCountFlags AttachmentSamples(PhysicalDevice device, VkFormat format, ImageUsageFlags usage)
    {
        var result = Api.GetPhysicalDeviceImageFormatProperties(device, format, ImageType.Type2D, ImageTiling.Optimal,
            usage, 0, out var properties);

        if (result == Result.ErrorFormatNotSupported)
            return 0;

        CheckResult(result, "vkGetPhysicalDeviceImageFormatProperties");
        return properties.SampleCounts;
    }

    private bool HasGraphicsQueue(PhysicalDevice device)
    {
        uint count = 0;
        Api.GetPhysicalDeviceQueueFamilyProperties(device, ref count, null);
        var queueFamilies = new QueueFamilyProperties[count];
        fixed (QueueFamilyProperties* pQueueFamilies = queueFamilies)
            Api.GetPhysicalDeviceQueueFamilyProperties(device, ref count, pQueueFamilies);

        for (int i = 0; i < queueFamilies.Length; i++)
            if ((queueFamilies[i].QueueFlags & QueueFlags.GraphicsBit) != 0)
                return true;
        return false;
    }

    private bool HasExtension(PhysicalDevice device, string name)
    {
        uint count = 0;
        Api.EnumerateDeviceExtensionProperties(device, (byte*)null, ref count, null);
        var extensionProperties = new ExtensionProperties[count];
        fixed (ExtensionProperties* pExtensionProperties = extensionProperties)
            Api.EnumerateDeviceExtensionProperties(device, (byte*)null, ref count, pExtensionProperties);

        for (int i = 0; i < extensionProperties.Length; i++)
        {
            fixed (byte* pName = extensionProperties[i].ExtensionName)
            {
                string extensionName = Marshal.PtrToStringAnsi((IntPtr)pName) ?? "";
                if (extensionName == name)
                    return true;
            }
        }
        return false;
    }

    private void CreateLogicalDevice()
    {
        // Pick the first graphics + present queue family. On Windows the
        // graphics queue is always presentation-capable on consumer GPUs, so
        // there's no need to query per-surface presentation support before
        // device creation (which would require a dummy surface).
        uint count = 0;
        Api.GetPhysicalDeviceQueueFamilyProperties(PhysicalDevice, ref count, null);
        var queueFamilies = new QueueFamilyProperties[count];
        fixed (QueueFamilyProperties* pQueueFamilies = queueFamilies)
            Api.GetPhysicalDeviceQueueFamilyProperties(PhysicalDevice, ref count, pQueueFamilies);

        GraphicsQueueFamily = uint.MaxValue;
        for (uint i = 0; i < queueFamilies.Length; i++)
            if ((queueFamilies[i].QueueFlags & QueueFlags.GraphicsBit) != 0)
            {
                GraphicsQueueFamily = i;
                break;
            }
        if (GraphicsQueueFamily == uint.MaxValue)
            throw new InvalidOperationException("No graphics queue family");

        float queuePriority = 1.0f;
        var queueInfo = new DeviceQueueCreateInfo
        {
            SType            = StructureType.DeviceQueueCreateInfo,
            QueueFamilyIndex = GraphicsQueueFamily,
            QueueCount       = 1,
            PQueuePriorities = &queuePriority,
        };

        var deviceExtensions = new List<string>();

        if (PresentationEnabled)
            deviceExtensions.Add(KhrSwapchain.ExtensionName);

        if (HasExtension(PhysicalDevice, "VK_KHR_portability_subset"))
            deviceExtensions.Add("VK_KHR_portability_subset");
        var deviceExtensionPtrs = new byte*[deviceExtensions.Count];
        for (int i = 0; i < deviceExtensions.Count; i++)
            deviceExtensionPtrs[i] = (byte*)Marshal.StringToHGlobalAnsi(deviceExtensions[i]);

        var enabledFeatures = new PhysicalDeviceFeatures
        {
            SamplerAnisotropy = Features.SamplerAnisotropy,
            FillModeNonSolid  = Features.FillModeNonSolid, // wireframe
        };

        try
        {
            fixed (byte** ppDeviceExtensions = deviceExtensionPtrs)
            {
                var deviceInfo = new DeviceCreateInfo
                {
                    SType                   = StructureType.DeviceCreateInfo,
                    QueueCreateInfoCount    = 1,
                    PQueueCreateInfos       = &queueInfo,
                    EnabledExtensionCount   = (uint)deviceExtensions.Count,
                    PpEnabledExtensionNames = ppDeviceExtensions,
                    PEnabledFeatures        = &enabledFeatures,
                };
                CheckResult(Api.CreateDevice(PhysicalDevice, in deviceInfo, null, out var device), "vkCreateDevice");
                Device = device;
            }
        }
        finally
        {
            for (int i = 0; i < deviceExtensionPtrs.Length; i++)
                Marshal.FreeHGlobal((IntPtr)deviceExtensionPtrs[i]);
        }

        _timestampBits = queueFamilies[GraphicsQueueFamily].TimestampValidBits;
        Api.GetDeviceQueue(Device, GraphicsQueueFamily, 0, out GraphicsQueue);
        if (PresentationEnabled && !Api.TryGetDeviceExtension(Instance, Device, out _swapchainApi))
            throw new InvalidOperationException("VK_KHR_swapchain not available on device");
    }

    // ========================================================= Memory helper

    internal uint FindMemoryType(uint typeBits, MemoryPropertyFlags required, MemoryPropertyFlags preferred = 0)
    {
        uint fallback = uint.MaxValue;

        for (uint i = 0; i < MemoryProperties.MemoryTypeCount; i++)
        {
            if ((typeBits & (1u << (int)i)) == 0)
                continue;

            var flags = MemoryProperties.MemoryTypes[(int)i].PropertyFlags;

            if ((flags & required) != required)
                continue;

            if ((flags & preferred) == preferred)
                return i;

            if (fallback == uint.MaxValue)
                fallback = i;
        }

        if (fallback != uint.MaxValue)
            return fallback;

        throw new InvalidOperationException($"No suitable memory type for required flags {required}");
    }

    internal DeviceMemory AllocMemory(ulong size, uint typeBits, MemoryPropertyFlags required, MemoryPropertyFlags preferred = 0)
    {
        var allocInfo = new MemoryAllocateInfo
        {
            SType           = StructureType.MemoryAllocateInfo,
            AllocationSize  = size,
            MemoryTypeIndex = FindMemoryType(typeBits, required, preferred),
        };
        CheckAllocation(Api.AllocateMemory(Device, in allocInfo, null, out var memory), "vkAllocateMemory");
        return memory;
    }

    // ========================================================= Shared layouts

    private void CreateSharedDescriptorLayout()
    {
        // Layout matches what the shaders declare via VK_BINDING:
        //   binding 0 = ViewParams cbuffer
        //   binding 1 = Atlas texture
        //   binding 2 = Atlas sampler
        //   binding 3 = first storage buffer (read-only StructuredBuffer)
        // The C# side uses ConstantBuffers[0] / Textures[0] / Samplers[0] /
        // StorageBuffers[0] respectively. If a future shader needs a second
        // cbuf / texture, extend this layout *and* the VK_BINDING numbers in
        // the HLSL. A shader that does not declare a binding leaves it unused,
        // so a set may leave it unwritten.
        const int bindingCount = 4;
        var layoutBindings = stackalloc DescriptorSetLayoutBinding[bindingCount]
        {
            new()
            {
                Binding         = 0,
                DescriptorType  = DescriptorType.UniformBuffer,
                DescriptorCount = 1,
                StageFlags      = ShaderStageFlags.VertexBit | ShaderStageFlags.FragmentBit,
            },
            new()
            {
                Binding         = 1,
                DescriptorType  = DescriptorType.SampledImage,
                DescriptorCount = 1,
                StageFlags      = ShaderStageFlags.VertexBit | ShaderStageFlags.FragmentBit,
            },
            new()
            {
                Binding         = 2,
                DescriptorType  = DescriptorType.Sampler,
                DescriptorCount = 1,
                StageFlags      = ShaderStageFlags.VertexBit | ShaderStageFlags.FragmentBit,
            },
            new()
            {
                Binding         = 3,
                DescriptorType  = DescriptorType.StorageBuffer,
                DescriptorCount = 1,
                StageFlags      = ShaderStageFlags.VertexBit | ShaderStageFlags.FragmentBit,
            },
        };
        var layoutInfo = new DescriptorSetLayoutCreateInfo
        {
            SType        = StructureType.DescriptorSetLayoutCreateInfo,
            BindingCount = bindingCount,
            PBindings    = layoutBindings,
        };
        CheckResult(Api.CreateDescriptorSetLayout(Device, in layoutInfo, null, out var descriptorLayout), "vkCreateDescriptorSetLayout");
        SharedDescLayout = descriptorLayout;

        var pushConstantRange = new PushConstantRange
        {
            StageFlags = ShaderStageFlags.VertexBit | ShaderStageFlags.FragmentBit,
            Offset     = 0,
            Size       = (uint)RhiLimits.PushConstantSize,
        };
        var setLayout = SharedDescLayout;
        var pipelineLayoutInfo = new PipelineLayoutCreateInfo
        {
            SType                  = StructureType.PipelineLayoutCreateInfo,
            SetLayoutCount         = 1,
            PSetLayouts            = &setLayout,
            PushConstantRangeCount = 1,
            PPushConstantRanges    = &pushConstantRange,
        };
        CheckResult(Api.CreatePipelineLayout(Device, in pipelineLayoutInfo, null, out var pipelineLayout), "vkCreatePipelineLayout");
        SharedPipelineLayout = pipelineLayout;
    }

    private void CreateFrameResources()
    {
        var commandPoolInfo = new CommandPoolCreateInfo
        {
            SType            = StructureType.CommandPoolCreateInfo,
            QueueFamilyIndex = GraphicsQueueFamily,
            Flags            = CommandPoolCreateFlags.ResetCommandBufferBit,
        };
        CheckResult(Api.CreateCommandPool(Device, in commandPoolInfo, null, out var commandPool), "vkCreateCommandPool");
        GraphicsPool = commandPool;

        var commandBufferAllocInfo = new CommandBufferAllocateInfo
        {
            SType              = StructureType.CommandBufferAllocateInfo,
            CommandPool        = GraphicsPool,
            Level              = CommandBufferLevel.Primary,
            CommandBufferCount = 1,
        };
        CommandBuffer commandBuffer = default;
        if (Api.AllocateCommandBuffers(Device, in commandBufferAllocInfo, &commandBuffer) != Result.Success)
            throw new InvalidOperationException("vkAllocateCommandBuffers failed");
        FrameCmd = commandBuffer;
        CheckResult(Api.AllocateCommandBuffers(Device, in commandBufferAllocInfo, &commandBuffer), "vkAllocateCommandBuffers");
        _uploadCommands = commandBuffer;

        var fenceInfo = new FenceCreateInfo
        {
            SType = StructureType.FenceCreateInfo,
            Flags = FenceCreateFlags.SignaledBit, // start signalled so the first WaitForFences passes
        };
        CheckResult(Api.CreateFence(Device, in fenceInfo, null, out var fence), "vkCreateFence");
        FrameFence = fence;
    }

    private DescriptorPool CreateDescriptorPool()
    {
        // Each shared layout consumes one descriptor of each type.
        const int poolSizeCount = 4;
        var poolSizes = stackalloc DescriptorPoolSize[poolSizeCount]
        {
            new() { Type = DescriptorType.UniformBuffer, DescriptorCount = SetsPerPool },
            new() { Type = DescriptorType.SampledImage,  DescriptorCount = SetsPerPool },
            new() { Type = DescriptorType.Sampler,       DescriptorCount = SetsPerPool },
            new() { Type = DescriptorType.StorageBuffer, DescriptorCount = SetsPerPool },
        };
        var descriptorPoolInfo = new DescriptorPoolCreateInfo
        {
            SType         = StructureType.DescriptorPoolCreateInfo,
            MaxSets       = SetsPerPool,
            PoolSizeCount = poolSizeCount,
            PPoolSizes    = poolSizes,
            Flags         = 0, // no individual free -- the whole pool resets each frame
        };
        CheckResult(Api.CreateDescriptorPool(Device, in descriptorPoolInfo, null, out var descriptorPool), "vkCreateDescriptorPool");
        return descriptorPool;
    }

    internal DescriptorSet AllocateDescriptorSet()
    {
        int index = _descriptorSetCount / SetsPerPool;

        // Only recycle pools reached by this frame. BeginCommandList has already waited for the fence.
        if (index == _descriptorPools.Count)
            _descriptorPools.Add(CreateDescriptorPool());
        else if (_descriptorSetCount % SetsPerPool == 0)
            CheckResult(Api.ResetDescriptorPool(Device, _descriptorPools[index], 0), "vkResetDescriptorPool");

        var layout = SharedDescLayout;
        var info = new DescriptorSetAllocateInfo
        {
            SType = StructureType.DescriptorSetAllocateInfo,
            DescriptorPool = _descriptorPools[index],
            DescriptorSetCount = 1,
            PSetLayouts = &layout
        };

        DescriptorSet set;
        CheckResult(Api.AllocateDescriptorSets(Device, in info, &set), "vkAllocateDescriptorSets");
        _descriptorSetCount++;
        return set;
    }

    internal uint AllocHandle() => _nextHandle++;

    // Deferred resource destruction. The backend runs a single frame in
    // flight, so a buffer / texture / sampler / pipeline stays GPU-visible
    // until the NEXT BeginCommandList drains the previous frame's fence.
    // Freeing one immediately races that in-flight frame
    // (VUID-vkDestroy*-*-00922 / sampler-01082 / ... -> device lost -> the next
    // WaitForFences hangs). Destroy() therefore only unregisters the handle
    // and queues the real free here; the queue is flushed at the start of
    // every BeginCommandList, once the previous frame is provably complete.
    private readonly List<Action> _pendingDeletes = new();

    private void FlushPendingDeletes()
    {
        if (_pendingDeletes.Count == 0)
            return;
        foreach (var deleteAction in _pendingDeletes) deleteAction();
        _pendingDeletes.Clear();
    }

    public void Dispose()
    {
        // Guard against double-dispose: a second call would run WaitIdle() and
        // Api.* against an already-destroyed device / disposed Api and crash
        // with an access violation.
        if (_disposed)
            return;
        WaitIdle();
        _disposed = true;

        if (_timestampPool.Handle != 0)
            Api.DestroyQueryPool(Device, _timestampPool, null);

        ReleaseTransferBuffer(ref _upload);
        ReleaseTransferBuffer(ref _readback);
        FlushPendingDeletes();

        foreach (var swapchain in Swapchains.Values) DestroySwapchainInternal(swapchain);
        foreach (var pipeline  in Pipelines.Values)  DestroyPipelineInternal(pipeline);
        foreach (var sampler   in Samplers.Values)   Api.DestroySampler(Device, sampler.Handle, null);
        foreach (var texture   in Textures.Values)   ReleaseImage(texture);
        foreach (var buffer    in Buffers.Values)    DestroyBufferInternal(buffer);

        foreach (var renderPass in RenderPassCache.Values)
            Api.DestroyRenderPass(Device, renderPass, null);

        if (_pipelineCache.Handle != 0)
            Api.DestroyPipelineCache(Device, _pipelineCache, null);

        RenderPassCache.Clear();
        Swapchains.Clear();
        Pipelines.Clear();
        Samplers.Clear();
        Textures.Clear();
        Buffers.Clear();

        foreach (var pool in _descriptorPools)
            Api.DestroyDescriptorPool(Device, pool, null);

        _descriptorPools.Clear();

        if (FrameFence.Handle           != 0) Api.DestroyFence(Device, FrameFence, null);
        if (GraphicsPool.Handle         != 0) Api.DestroyCommandPool(Device, GraphicsPool, null);
        if (SharedPipelineLayout.Handle != 0) Api.DestroyPipelineLayout(Device, SharedPipelineLayout, null);
        if (SharedDescLayout.Handle     != 0) Api.DestroyDescriptorSetLayout(Device, SharedDescLayout, null);
        if (Device.Handle               != 0) Api.DestroyDevice(Device, null);
        if (DebugMessenger.Handle != 0 && DebugUtils != null)
            DebugUtils.DestroyDebugUtilsMessenger(Instance, DebugMessenger, null);
        _swapchainApi?.Dispose();
        _surfaceApi?.Dispose();
        DebugUtils?.Dispose();
        if (Instance.Handle             != 0) Api.DestroyInstance(Instance, null);
        Api.Dispose();
    }

    // Set once Dispose() has destroyed the device -- blocks any further
    // WaitIdle() / swapchain teardown from touching freed Vulkan handles.
    private bool _disposed;

    public void WaitIdle()
    {
        if (_disposed || Device.Handle == 0)
            return;

        try
        {
            FlushUploads();
        }
        catch (InvalidOperationException exception)
        {
            // A lost device refuses the recorded uploads. The callers wait before they release resources, which must still work then.
            DebugLog($"Uploads dropped before a wait: {exception.Message}");
        }

        Api.DeviceWaitIdle(Device);
        CollectTiming();
    }

    // ================================================================ Buffers

    public BufferHandle CreateBuffer(in BufferDesc desc, ReadOnlySpan<byte> initialData)
    {
        BufferDesc.ValidateWrite(desc.SizeBytes, 0, initialData.Length);

        bool isDynamic = desc.Usage == BufferUsage.DynamicUniform || desc.Usage == BufferUsage.DynamicVertex;

        // Usage flags for the GPU-side buffer.
        BufferUsageFlags usageFlags = 0;
        if ((desc.BindFlags & BufferBindFlags.Vertex)     != 0) usageFlags |= BufferUsageFlags.VertexBufferBit;
        if ((desc.BindFlags & BufferBindFlags.Index)      != 0) usageFlags |= BufferUsageFlags.IndexBufferBit;
        if ((desc.BindFlags & BufferBindFlags.Constant)   != 0) usageFlags |= BufferUsageFlags.UniformBufferBit;
        if ((desc.BindFlags & BufferBindFlags.Structured) != 0) usageFlags |= BufferUsageFlags.StorageBufferBit;
        // Every buffer also needs TransferDst so it can receive a staging copy
        // (immutable + initialData, and the dynamic UpdateBuffer fallback).
        usageFlags |= BufferUsageFlags.TransferDstBit;

        var bufferInfo = new BufferCreateInfo
        {
            SType       = StructureType.BufferCreateInfo,
            Size        = (ulong)desc.SizeBytes,
            Usage       = usageFlags,
            SharingMode = SharingMode.Exclusive,
        };
        var resource = new VkBufferRes
        {
            Size = (ulong)desc.SizeBytes,
            Usage = desc.Usage,
            BindFlags = desc.BindFlags
        };
        CheckAllocation(Api.CreateBuffer(Device, in bufferInfo, null, out var buffer), "vkCreateBuffer");
        resource.Handle = buffer;

        try
        {
            Api.GetBufferMemoryRequirements(Device, buffer, out var requirements);
            var flags = isDynamic
                ? MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit
                : MemoryPropertyFlags.DeviceLocalBit;
            resource.Memory = AllocMemory(requirements.Size, requirements.MemoryTypeBits, flags);
            CheckAllocation(Api.BindBufferMemory(Device, buffer, resource.Memory, 0), "vkBindBufferMemory");

            if (isDynamic)
            {
                void* mapped;
                CheckResult(Api.MapMemory(Device, resource.Memory, 0, requirements.Size, 0, &mapped), "vkMapMemory");
                resource.Mapped = mapped;
                initialData.CopyTo(new Span<byte>(mapped, initialData.Length));
            }
            else if (!initialData.IsEmpty)
            {
                UploadImmutable(resource, initialData);
            }
        }
        catch
        {
            DestroyBufferInternal(resource);
            throw;
        }

        uint id = AllocHandle();
        Buffers[id] = resource;
        return new BufferHandle(id);
    }

    public void Destroy(BufferHandle handle)
    {
        if (Buffers.Remove(handle.Id, out var buffer))
            _pendingDeletes.Add(() => DestroyBufferInternal(buffer));
    }

    private void DestroyBufferInternal(VkBufferRes buffer)
    {
        if (buffer.Mapped != null)
            Api.UnmapMemory(Device, buffer.Memory);

        Api.DestroyBuffer(Device, buffer.Handle, null);

        if (buffer.Memory.Handle != 0)
            Api.FreeMemory(Device, buffer.Memory, null);
    }

    // =============================================================== Textures

    public TextureHandle CreateTexture(in TextureDesc desc, ReadOnlySpan<byte> initialData)
    {
        desc.Validate(Capabilities, SampleCount, initialData);

        bool hasColor  = (desc.BindFlags & TextureBindFlags.RenderTarget)   != 0;
        bool hasDepth  = (desc.BindFlags & TextureBindFlags.DepthStencil)   != 0;
        bool hasShader = (desc.BindFlags & TextureBindFlags.ShaderResource) != 0;

        var aspect     = VkMapping.AspectOf(desc.Format);
        var imageUsage = ImageUsageFlags.None;
        if (hasShader) imageUsage |= ImageUsageFlags.SampledBit;
        if (hasColor)  imageUsage |= ImageUsageFlags.ColorAttachmentBit;
        if (hasDepth)  imageUsage |= ImageUsageFlags.DepthStencilAttachmentBit;

        // Atlases receive incremental uploads and thumbnail capture reads back render targets.
        imageUsage |= TextureTransfers;

        int mipLevels = Math.Max(1, desc.MipLevels);
        var imageInfo = new ImageCreateInfo
        {
            SType         = StructureType.ImageCreateInfo,
            ImageType     = ImageType.Type2D,
            Format        = AttachmentFormat(desc.Format),
            Extent        = new Extent3D((uint)desc.Width, (uint)desc.Height, 1),
            MipLevels     = (uint)mipLevels,
            ArrayLayers   = (uint)desc.ArrayLayers,
            Samples       = VkMapping.ToSampleCount(desc.Samples),
            Tiling        = ImageTiling.Optimal,
            Usage         = imageUsage,
            SharingMode   = SharingMode.Exclusive,
            InitialLayout = ImageLayout.Undefined,
            Flags         = desc.Kind == TextureKind.TextureCube ? ImageCreateFlags.CreateCubeCompatibleBit : 0,
        };
        var textureRes = new VkTextureRes
        {
            Format        = desc.Format,
            Width         = desc.Width,
            Height        = desc.Height,
            MipLevels     = mipLevels,
            ArrayLayers   = desc.ArrayLayers,
            Samples       = desc.Samples,
            BindFlags     = desc.BindFlags,
            Aspect        = aspect,
            CurrentLayout = ImageLayout.Undefined,
        };

        try
        {
            AllocateImage(textureRes, imageInfo, aspect, desc.Kind);

            if (!initialData.IsEmpty)
            {
                UploadTexture(textureRes, 0, 0, 0, desc.Width, desc.Height,
                    checked(desc.Width * TextureUpload.BytesPerPixel(desc.Format)), initialData);
            }
            else if (hasShader)
            {
                TransitionImage(BeginUploads(), textureRes, ImageLayout.ShaderReadOnlyOptimal);
            }
            else if (hasColor)
            {
                TransitionImage(BeginUploads(), textureRes, ImageLayout.ColorAttachmentOptimal);
            }
            else if (hasDepth)
            {
                TransitionImage(BeginUploads(), textureRes, ImageLayout.DepthStencilAttachmentOptimal);
            }
        }
        catch
        {
            ReleaseImage(textureRes);
            throw;
        }

        uint id = AllocHandle();
        Textures[id] = textureRes;
        return new TextureHandle(id);
    }

    // The owner releases partially initialized images if allocation or view creation fails.
    private void AllocateImage(VkImageRes resource, in ImageCreateInfo info, ImageAspectFlags aspect, TextureKind kind)
    {
        CheckAllocation(Api.CreateImage(Device, in info, null, out var image), "vkCreateImage");
        resource.Image = image;
        Api.GetImageMemoryRequirements(Device, image, out var requirements);
        resource.Memory = AllocMemory(requirements.Size, requirements.MemoryTypeBits, MemoryPropertyFlags.DeviceLocalBit);
        CheckAllocation(Api.BindImageMemory(Device, image, resource.Memory, 0), "vkBindImageMemory");
        resource.View = CreateImageView(image, info.Format, aspect, info.MipLevels, info.ArrayLayers, kind);
    }

    private ImageView CreateImageView(Image image, VkFormat format, ImageAspectFlags aspect, uint mipLevels, uint arrayLayers, TextureKind kind)
    {
        var viewInfo = new ImageViewCreateInfo
        {
            SType    = StructureType.ImageViewCreateInfo,
            Image    = image,
            ViewType = kind == TextureKind.Texture2DArray || arrayLayers > 1 ? ImageViewType.Type2DArray : ImageViewType.Type2D,
            Format   = format,
            SubresourceRange = new ImageSubresourceRange
            {
                AspectMask     = aspect,
                BaseMipLevel   = 0,
                LevelCount     = mipLevels,
                BaseArrayLayer = 0,
                LayerCount     = arrayLayers,
            },
        };
        CheckAllocation(Api.CreateImageView(Device, in viewInfo, null, out var view), "vkCreateImageView");
        return view;
    }

    public void UpdateTexture(TextureHandle handle, int subresource, int x, int y, int width, int height,
        int rowPitchBytes, ReadOnlySpan<byte> data)
    {
        UploadTexture(Textures[handle.Id], subresource, x, y, width, height, rowPitchBytes, data);
    }
    public void Destroy(TextureHandle handle)
    {
        if (Textures.Remove(handle.Id, out var texture))
            _pendingDeletes.Add(() => ReleaseImage(texture));
    }

    private void ReleaseImage(VkImageRes resource)
    {
        if (resource.View.Handle != 0)
            Api.DestroyImageView(Device, resource.View, null);

        if (resource.Image.Handle != 0)
            Api.DestroyImage(Device, resource.Image, null);

        if (resource.Memory.Handle != 0)
            Api.FreeMemory(Device, resource.Memory, null);

        resource.View = default;
        resource.Image = default;
        resource.Memory = default;
    }

    internal void TransitionImage(CommandBuffer commandBuffer, VkTextureRes texture, ImageLayout newLayout)
    {
        if (texture.CurrentLayout == newLayout)
            return;
        var barrier = new ImageMemoryBarrier
        {
            SType               = StructureType.ImageMemoryBarrier,
            OldLayout           = texture.CurrentLayout,
            NewLayout           = newLayout,
            SrcQueueFamilyIndex = Vk.QueueFamilyIgnored,
            DstQueueFamilyIndex = Vk.QueueFamilyIgnored,
            Image               = texture.Image,
            SubresourceRange    = new ImageSubresourceRange
            {
                AspectMask     = texture.Aspect,
                BaseMipLevel   = 0, LevelCount = (uint)texture.MipLevels,
                BaseArrayLayer = 0, LayerCount = (uint)texture.ArrayLayers,
            },
        };
        // Conservative access masks -- the AllCommands stage covers everything;
        // overkill but simple.
        barrier.SrcAccessMask = AccessFlags.MemoryReadBit | AccessFlags.MemoryWriteBit;
        barrier.DstAccessMask = AccessFlags.MemoryReadBit | AccessFlags.MemoryWriteBit;
        Api.CmdPipelineBarrier(commandBuffer,
                               PipelineStageFlags.AllCommandsBit, PipelineStageFlags.AllCommandsBit, 0,
                               0, null, 0, null, 1, in barrier);
        texture.CurrentLayout = newLayout;
    }

    // =============================================================== Samplers

    public SamplerHandle CreateSampler(in SamplerDesc desc)
    {
        bool anisotropyEnabled = desc.MinFilter == FilterMode.Anisotropic && Features.SamplerAnisotropy;
        var samplerInfo = new SamplerCreateInfo
        {
            SType            = StructureType.SamplerCreateInfo,
            MagFilter        = desc.MagFilter == FilterMode.Nearest ? Filter.Nearest : Filter.Linear,
            MinFilter        = desc.MinFilter == FilterMode.Nearest ? Filter.Nearest : Filter.Linear,
            MipmapMode       = desc.MipFilter == FilterMode.Nearest ? SamplerMipmapMode.Nearest : SamplerMipmapMode.Linear,
            AddressModeU     = VkMapping.ToVk(desc.AddressU),
            AddressModeV     = VkMapping.ToVk(desc.AddressV),
            AddressModeW     = VkMapping.ToVk(desc.AddressW),
            MipLodBias       = 0,
            AnisotropyEnable = anisotropyEnabled,
            MaxAnisotropy    = anisotropyEnabled
                               ? Math.Min(desc.MaxAnisotropy, (int)Limits.MaxSamplerAnisotropy)
                               : 1,
            CompareEnable    = false,
            CompareOp        = Silk.NET.Vulkan.CompareOp.Never,
            MinLod           = 0,
            MaxLod           = Vk.LodClampNone,
            BorderColor      = BorderColor.FloatTransparentBlack,
            UnnormalizedCoordinates = false,
        };
        CheckResult(Api.CreateSampler(Device, in samplerInfo, null, out var sampler), "vkCreateSampler");

        uint id = AllocHandle();
        Samplers[id] = new VkSamplerRes { Handle = sampler };
        return new SamplerHandle(id);
    }

    public void Destroy(SamplerHandle handle)
    {
        if (Samplers.Remove(handle.Id, out var sampler))
            _pendingDeletes.Add(() => Api.DestroySampler(Device, sampler.Handle, null));
    }

    // ========================================================= Command stream

    private VkCommandList? _activeCmd;

    // Swapchain whose frame was submitted and is now waiting to be presented.
    // Cleared by BeginCommandList; Present only proceeds for a matching entry,
    // so a Present after an abandoned (re-entrant) frame can't hang forever
    // waiting on a render-finished semaphore that was never signalled.
    private VkSwapchainRes? _pendingPresent;

    private bool _frameSubmitted;

    private void WaitForFrame()
    {
        if (!_frameSubmitted)
            return;

        var fence = FrameFence;
        CheckResult(Api.WaitForFences(Device, 1, in fence, true, ulong.MaxValue), "vkWaitForFences");
        _frameSubmitted = false;
        CollectTiming();
    }

    private static void CheckAllocation(Result result, string operation)
    {
        if (result == Result.ErrorOutOfDeviceMemory)
            throw new InsufficientMemoryException($"{operation} failed with {result}.");

        CheckResult(result, operation);
    }

    private static void CheckResult(Result result, string operation)
    {
        if (result != Result.Success)
            throw new InvalidOperationException($"{operation} failed with {result}.");
    }

    private void SubmitFrame(in SubmitInfo submitInfo)
    {
        var fence = FrameFence;
        CheckResult(Api.ResetFences(Device, 1, in fence), "vkResetFences");
        CheckResult(Api.QueueSubmit(GraphicsQueue, 1, in submitInfo, fence), "vkQueueSubmit");
        _frameSubmitted = true;
    }

    public ICommandList BeginCommandList()
    {
        // A previous command list -- abandoned, or the outer frame of a
        // re-entrant render -- must stop touching the shared command buffer
        // once it is reset below.
        if (_activeCmd != null) _activeCmd.Disowned = true;
        _pendingPresent = null;

        FrameRecording = false;

        WaitForFrame();

        if (!_recordingUploads)
            FlushPendingDeletes();

        CheckResult(Api.ResetCommandBuffer(FrameCmd, 0), "vkResetCommandBuffer");
        _descriptorSetCount = 0;
        FrameDescriptors.Clear();
        var beginInfo = new CommandBufferBeginInfo
        {
            SType = StructureType.CommandBufferBeginInfo,
            Flags = CommandBufferUsageFlags.OneTimeSubmitBit,
        };
        CheckResult(Api.BeginCommandBuffer(FrameCmd, in beginInfo), "vkBeginCommandBuffer");
        FrameRecording = true;

        _activeCmd = new VkCommandList(this, FrameCmd);
        return _activeCmd;
    }

    public void Submit(ICommandList commandList)
    {
        if (!FrameRecording)
            return;
        var vkCommandList = (VkCommandList)commandList;
        // A stale command list -- a newer BeginCommandList already took over
        // the shared command buffer -- must not finalise this frame.
        if (vkCommandList != _activeCmd)
            return;
        vkCommandList.Finish();
        CheckResult(Api.EndCommandBuffer(FrameCmd), "vkEndCommandBuffer");

        var commands = stackalloc CommandBuffer[2];
        int count = 0;

        if (_recordingUploads)
            commands[count++] = EndUploads();

        commands[count++] = FrameCmd;
        var submitInfo = new SubmitInfo
        {
            SType = StructureType.SubmitInfo,
            CommandBufferCount = (uint)count,
            PCommandBuffers = commands
        };

        var swapchain = vkCommandList.AcquiredSwapchain;
        var waitStage = PipelineStageFlags.ColorAttachmentOutputBit;
        Semaphore available;
        Semaphore finished;

        if (swapchain is not null)
        {
            available = swapchain.ImageAvailable;
            finished = swapchain.RenderFinishedSemaphores[swapchain.CurrentImageIndex];
            submitInfo.WaitSemaphoreCount = 1;
            submitInfo.PWaitSemaphores = &available;
            submitInfo.PWaitDstStageMask = &waitStage;
            submitInfo.SignalSemaphoreCount = 1;
            submitInfo.PSignalSemaphores = &finished;
        }

        SubmitFrame(in submitInfo);
        _timingPending = vkCommandList.TimingRecorded;
        _pendingPresent = swapchain;
        FrameRecording = false;
        _activeCmd = null;
    }

    public bool Present(SwapchainHandle handle)
    {
        var swapchain = Swapchains[handle.Id];
        // Present only the swapchain whose frame was actually submitted this
        // cycle. Presenting an abandoned frame would wait on a render-finished
        // semaphore that was never signalled.
        if (swapchain != _pendingPresent || !swapchain.ImageAcquired)
            return false;

        _pendingPresent = null;

        // Wait on the same per-image semaphore Submit signalled for this image.
        var renderFinished  = swapchain.RenderFinishedSemaphores[swapchain.CurrentImageIndex];
        var swapchainHandle = swapchain.SwapchainHandle;
        var imageIndex      = swapchain.CurrentImageIndex;
        var presentInfo = new PresentInfoKHR
        {
            SType              = StructureType.PresentInfoKhr,
            WaitSemaphoreCount = 1,
            PWaitSemaphores    = &renderFinished,
            SwapchainCount     = 1,
            PSwapchains        = &swapchainHandle,
            PImageIndices      = &imageIndex,
        };
        var result = KhrSwapchain.QueuePresent(GraphicsQueue, in presentInfo);
        swapchain.ImageAcquired = false;

        if (result is Result.ErrorOutOfDateKhr or Result.SuboptimalKhr)
            swapchain.NeedsRebuild = true;
        else
            CheckResult(result, "vkQueuePresentKHR");

        return result != Result.ErrorOutOfDateKhr;
    }
}
