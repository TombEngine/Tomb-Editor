using TombLib.LevelData;

namespace TombEditor.Tests.Undo;

/// <summary>
/// Builds GPU-free editors for the undo tests. The synchronization context runs posted callbacks inline.
/// </summary>
internal static class UndoTestSupport
{
    public static Editor CreateEditor(TRVersion.Game version = TRVersion.Game.TombEngine)
        => new(new ImmediateSynchronizationContext(), new Configuration(), Level.CreateSimpleLevel(version));

    private sealed class ImmediateSynchronizationContext : SynchronizationContext
    {
        public override void Send(SendOrPostCallback callback, object? state)
            => callback(state);
    }
}
