using Silk.NET.Vulkan;

namespace TombLib.Rendering.Graphics.Backends.Vulkan;

public unsafe sealed partial class VkDevice
{
    private QueryPool _timestampPool;
    private uint _timestampBits;
    private bool _timingPending;

    /// <summary>Enables timestamp queries for the first render pass of each submission.</summary>
    public bool MeasureGpuTime { get; set; }

    /// <summary>Whether the selected graphics queue can record GPU timestamps.</summary>
    public bool SupportsGpuTiming => _timestampBits > 0;

    /// <summary>Duration of the last measured pass, excluding the subsequent readback.</summary>
    public double? LastGpuPassMilliseconds { get; private set; }

    internal void BeginTiming(CommandBuffer commands)
    {
        if (_timestampPool.Handle == 0)
        {
            var info = new QueryPoolCreateInfo
            {
                SType = StructureType.QueryPoolCreateInfo,
                QueryType = QueryType.Timestamp,
                QueryCount = 2
            };
            CheckResult(Api.CreateQueryPool(Device, in info, null, out _timestampPool), "vkCreateQueryPool");
        }

        Api.CmdResetQueryPool(commands, _timestampPool, 0, 2);
        Api.CmdWriteTimestamp(commands, PipelineStageFlags.TopOfPipeBit, _timestampPool, 0);
    }

    internal void EndTiming(CommandBuffer commands) =>
        Api.CmdWriteTimestamp(commands, PipelineStageFlags.BottomOfPipeBit, _timestampPool, 1);

    // Reuse the frame fence. Reading a submitted pair never adds a GPU wait.
    private void CollectTiming()
    {
        if (!_timingPending)
            return;

        _timingPending = false;
        ulong* ticks = stackalloc ulong[2];
        CheckResult(Api.GetQueryPoolResults(Device, _timestampPool, 0, 2, 2 * sizeof(ulong), ticks,
            sizeof(ulong), QueryResultFlags.Result64Bit), "vkGetQueryPoolResults");

        ulong mask = ulong.MaxValue >> (64 - (int)_timestampBits);
        ulong elapsed = unchecked(ticks[1] - ticks[0]) & mask;
        LastGpuPassMilliseconds = elapsed * (double)Limits.TimestampPeriod / 1_000_000.0;
    }
}
