using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nickelony.Toolkit.Commands;

namespace TombLib.Workbench.Commands;

public sealed partial class CommandHost
{
    // The gate opens first, so the batch sources see what it set up (who runs the batch), and it closes last. A source that cannot hold the batch refuses it whole, so a
    // batch never takes back its changes in one history and keeps them in another.
    private ICommandUndoHandle? OpenBatch(Func<string, IDisposable?>? beginBatch, string title)
    {
        Func<string, ICommandUndoHandle?>[] sources = _batchSnapshot;
        IDisposable? gate = beginBatch?.Invoke(title);
        var parts = new List<IDisposable>(sources.Length + 1);
        var steps = new List<ICommandUndoHandle>(sources.Length);

        if (gate is not null)
            parts.Add(gate);

        try
        {
            foreach (Func<string, ICommandUndoHandle?> source in sources)
            {
                if (source(title) is not { } step)
                {
                    CloseInReverse(parts);
                    return null;
                }

                parts.Add(step);
                steps.Add(step);
            }
        }
        catch
        {
            CloseInReverse(parts);
            throw;
        }

        if (steps.Count == 0)
        {
            CloseInReverse(parts);
            return null;
        }

        bool wasInBatch = _isInBatch.Value;

        _isInBatch.Value = true;

        return new BatchStep(this, parts, steps, wasInBatch);
    }

    // The step of a batch in every history of the host, under the gate of the batch. The runner calls it on the thread of the handlers, in the flow of the batch.
    private sealed class BatchStep(CommandHost host, List<IDisposable> parts, List<ICommandUndoHandle> steps, bool wasInBatch) : ICommandUndoHandle
    {
        // The newest history is taken back first, as the groups of a run close last opened first. When one refuses or fails after another took its part back, the batch is
        // neither kept nor taken back, so the reason says so; the steps that were not taken back stay to undo, because the runner disposes them next.
        public async ValueTask RevertAsync(CancellationToken cancellationToken)
        {
            for (int i = steps.Count - 1; i >= 0; i--)
            {
                try
                {
                    await steps[i].RevertAsync(cancellationToken);
                }
                catch (Exception exception) when (i < steps.Count - 1)
                {
                    throw new InvalidOperationException(
                        $"Part of the batch was taken back, but another part could not be, so it stays as a step to undo: {exception.Message}",
                        exception);
                }
            }
        }

        public void Dispose()
        {
            try
            {
                CloseInReverse(parts);
            }
            finally
            {
                host._isInBatch.Value = wasInBatch;
            }
        }
    }
}
