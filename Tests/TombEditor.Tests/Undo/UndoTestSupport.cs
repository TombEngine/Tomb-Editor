using TombLib.LevelData;
using TombLib.Services;

namespace TombEditor.Tests.Undo;

/// <summary>
/// Builds GPU-free editors for the undo tests. The synchronization context runs posted callbacks inline.
/// </summary>
internal static class UndoTestSupport
{
    public static Editor CreateEditor(TRVersion.Game version = TRVersion.Game.TombEngine)
        => new(new ImmediateSynchronizationContext(), new Configuration(), Level.CreateSimpleLevel(version));

    /// <summary>
    /// An owner for actions that take one but never show a window.
    /// </summary>
    public static IWindowOwner Owner { get; } = new FakeWindowOwner();

    private sealed class FakeWindowOwner : IWindowOwner
    {
        public nint Handle => 0;
    }

    private sealed class ImmediateSynchronizationContext : SynchronizationContext
    {
        public override void Send(SendOrPostCallback callback, object? state)
            => callback(state);
    }
}
