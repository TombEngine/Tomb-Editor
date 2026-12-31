using Silk.NET.Vulkan;

namespace TombLib.Rendering.Graphics.Backends.Vulkan;

public unsafe sealed partial class VkDevice
{
    private struct TransferBuffer
    {
        public Buffer Buffer;
        public DeviceMemory Memory;
        public byte* Data;
        public int Capacity;
    }

    private void ReleaseTransferBuffer(ref TransferBuffer transfer)
    {
        if (transfer.Data != null)
            Api.UnmapMemory(Device, transfer.Memory);

        if (transfer.Buffer.Handle != 0)
            Api.DestroyBuffer(Device, transfer.Buffer, null);

        if (transfer.Memory.Handle != 0)
            Api.FreeMemory(Device, transfer.Memory, null);

        transfer = default;
    }

    private void AllocateTransferBuffer(ref TransferBuffer transfer, int capacity, BufferUsageFlags usage)
    {
        ReleaseTransferBuffer(ref transfer);
        var info = new BufferCreateInfo
        {
            SType = StructureType.BufferCreateInfo,
            Size = (ulong)capacity,
            Usage = usage,
            SharingMode = SharingMode.Exclusive
        };

        try
        {
            CheckResult(Api.CreateBuffer(Device, in info, null, out transfer.Buffer), "vkCreateBuffer");
            Api.GetBufferMemoryRequirements(Device, transfer.Buffer, out var requirements);
            // Write-combined memory works well for uploads but can be very slow to read on the CPU.
            var preferred = usage.HasFlag(BufferUsageFlags.TransferDstBit) ? MemoryPropertyFlags.HostCachedBit : 0;
            transfer.Memory = AllocMemory(requirements.Size, requirements.MemoryTypeBits,
                MemoryPropertyFlags.HostVisibleBit | MemoryPropertyFlags.HostCoherentBit, preferred);
            CheckResult(Api.BindBufferMemory(Device, transfer.Buffer, transfer.Memory, 0), "vkBindBufferMemory");
            void* mapped;
            CheckResult(Api.MapMemory(Device, transfer.Memory, 0, (ulong)capacity, 0, &mapped), "vkMapMemory");
            transfer.Data = (byte*)mapped;
            transfer.Capacity = capacity;
        }
        catch
        {
            ReleaseTransferBuffer(ref transfer);
            throw;
        }
    }
}
