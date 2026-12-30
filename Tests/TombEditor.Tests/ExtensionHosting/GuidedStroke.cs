using Microsoft.Extensions.DependencyInjection;
using System.Threading.Channels;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombLib.LevelData;

namespace TombEditor.Tests.ExtensionHosting;

/// <summary>A stroke whose tool does what the test says, one thing after the other.</summary>
internal sealed class GuidedStroke
{
    private const int Patience = 10000;

    private readonly Channel<(Func<Task> Work, TaskCompletionSource Done)> _work = Channel.CreateUnbounded<(Func<Task>, TaskCompletionSource)>();
    private readonly LevelEditRig _rig;

    /// <summary>Begins the stroke.</summary>
    /// <param name="rig">The level.</param>
    /// <param name="room">The room that is pressed, or <see langword="null"/> for the hall.</param>
    public GuidedStroke(LevelEditRig rig, Room? room = null)
    {
        _rig = rig;
        Strokes = rig.Services.GetRequiredService<ToolStrokes>();
        Stroke = Strokes.Begin(new ExtensionTool("Test", "Test", new LevelTool("Paint", "Paint", WorkAsync)), null, new ToolPoint { Room = rig.IdOf(room ?? rig.Hall), Position = default, PositionInRoom = default, SectorX = 1, SectorZ = 1 });
    }

    public ToolStrokes Strokes { get; }

    public RunningStroke Stroke { get; }

    public LevelEditOutcome Apply(params LevelChange[] changes)
    {
        LevelEditOutcome? outcome = null;

        Do(async () => outcome = await _rig.Edits.ApplyAsync(new LevelEdit("Part", changes)));

        return outcome!;
    }

    public void Do(Func<Task> work)
    {
        var done = new TaskCompletionSource();

        _work.Writer.TryWrite((work, done));
        done.Task.WaitAsync(TimeSpan.FromMilliseconds(Patience)).GetAwaiter().GetResult();
    }

    /// <summary>Ends the work, also of a cancelled stroke, and waits until the history has its step.</summary>
    /// <param name="failure">What the tool fails with, or <see langword="null"/>. The step may not be open then.</param>
    public void End(Exception? failure = null)
    {
        LegacyUndoBridge bridge = _rig.Workspace.Undo.Bridge;
        bool isStepOpen = Stroke.Step is { IsOpen: true, HasChanges: true };
        var recorded = new TaskCompletionSource();

        // Without a UI thread the stroke ends on the thread of its tool, where it is no longer working a moment before its step is recorded.
        bridge.StackChanged += NoteStep;
        _work.Writer.TryComplete(failure);
        Assert.IsTrue(SpinWait.SpinUntil(() => !Strokes.IsWorking && (!isStepOpen || recorded.Task.IsCompleted), Patience));
        bridge.StackChanged -= NoteStep;

        void NoteStep(object? sender, EventArgs arguments)
            => recorded.TrySetResult();
    }

    private async Task WorkAsync(ToolStroke stroke)
    {
        await foreach ((Func<Task> work, TaskCompletionSource done) in _work.Reader.ReadAllAsync())
        {
            await work();
            done.SetResult();
        }
    }
}
