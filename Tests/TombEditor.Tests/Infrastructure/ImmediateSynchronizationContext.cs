namespace TombEditor.Tests.Infrastructure;

/// <summary>A synchronization context that runs a callback at once on the calling thread.</summary>
internal sealed class ImmediateSynchronizationContext : SynchronizationContext
{
    public override void Send(SendOrPostCallback callback, object? state)
        => callback(state);
}
