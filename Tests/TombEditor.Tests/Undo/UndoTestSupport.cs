using TombEditor.Tests.Infrastructure;
using TombLib.LevelData;
using TombLib.Services;

namespace TombEditor.Tests.Undo;

/// <summary>
/// Builds GPU-free editors for the undo tests. The synchronization context runs posted callbacks inline.
/// </summary>
internal static class UndoTestSupport
{
    public static Editor CreateEditor(TRVersion.Game version = TRVersion.Game.TombEngine)
        => CreateEditor(new ImmediateSynchronizationContext(), version);

    /// <summary>
    /// Builds an editor with a synchronization context of the test, for example one that keeps posted callbacks until the test thread
    /// runs them.
    /// </summary>
    public static Editor CreateEditor(SynchronizationContext context, TRVersion.Game version = TRVersion.Game.TombEngine)
        => new(context, new Configuration(), TestSettings.Create(), Level.CreateSimpleLevel(version));

    /// <summary>
    /// Builds an editor with a configuration of the test, for example one that keeps more undo steps than the default.
    /// </summary>
    public static Editor CreateEditor(Configuration configuration, TRVersion.Game version = TRVersion.Game.TombEngine)
        => new(new ImmediateSynchronizationContext(), configuration, TestSettings.Create(), Level.CreateSimpleLevel(version));

    /// <summary>
    /// An owner for actions that take one but never show a window.
    /// </summary>
    public static IWindowOwner Owner { get; } = new FakeWindowOwner();

    private sealed class FakeWindowOwner : IWindowOwner
    {
        public nint Handle => 0;
    }

    /// <summary>
    /// Runs sent callbacks at once and keeps posted callbacks until <see cref="RunPending"/> runs them on the calling thread, like the
    /// UI thread of the editor does, so that the state of the editor is only touched by the test thread.
    /// </summary>
    internal sealed class QueuedSynchronizationContext : SynchronizationContext
    {
        private readonly System.Collections.Concurrent.BlockingCollection<(SendOrPostCallback Callback, object? State)> _posted = [];

        public override void Send(SendOrPostCallback callback, object? state)
            => callback(state);

        public override void Post(SendOrPostCallback callback, object? state)
            => _posted.Add((callback, state));

        /// <summary>
        /// Runs the posted callbacks, waiting up to the timeout for the first one. Returns whether any ran.
        /// </summary>
        public bool RunPending(TimeSpan timeout)
        {
            bool ran = false;

            while (_posted.TryTake(out var item, ran ? TimeSpan.Zero : timeout))
            {
                item.Callback(item.State);
                ran = true;
            }

            return ran;
        }
    }

    private sealed class ImmediateSynchronizationContext : SynchronizationContext
    {
        public override void Send(SendOrPostCallback callback, object? state)
            => callback(state);
    }
}
