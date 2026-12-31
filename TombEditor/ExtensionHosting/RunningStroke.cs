#nullable enable

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using TombEditor.Extensions;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// One stroke of a tool of an extension. The view adds the points on the UI thread, and the tool reads them on its own.
/// </summary>
internal sealed class RunningStroke : ToolStroke
{
    private readonly Channel<ToolPoint> _points = Channel.CreateUnbounded<ToolPoint>(new UnboundedChannelOptions { SingleWriter = true });
    private readonly CancellationTokenSource _cancellation = new();

    private ToolPoint _last;

    /// <summary>Initializes a new instance of the <see cref="RunningStroke"/> class with its first point.</summary>
    /// <param name="tool">The tool.</param>
    /// <param name="shape">The shape of the tool, which the stroke keeps.</param>
    /// <param name="press">What was pressed.</param>
    /// <param name="history">The undo history of the level that the stroke works on.</param>
    public RunningStroke(ExtensionTool tool, ToolShape? shape, ToolPoint press, EditorUndoManager history)
    {
        Tool = tool;
        Shape = shape;
        Press = _last = press;
        History = history;
        Step = new HeldUndoStep(tool.Tool.Title);
        _points.Writer.TryWrite(press);
    }

    /// <summary>Gets the tool.</summary>
    public ExtensionTool Tool { get; }

    /// <inheritdoc />
    public override ToolPoint Press { get; }

    /// <inheritdoc />
    public override ToolShape? Shape { get; }

    /// <inheritdoc />
    public override CancellationToken CancellationToken => _cancellation.Token;

    /// <summary>
    /// Gets the undo history of the level that the stroke works on, or <see langword="null"/> when the stroke is over. The extension can keep the stroke, or begin something in its work that does, and
    /// must not keep a closed level with it.
    /// </summary>
    public EditorUndoManager? History { get; private set; }

    /// <summary>Gets the undo step that takes in what the stroke changes.</summary>
    public HeldUndoStep Step { get; }

    /// <summary>Gets a value indicating whether the stroke was cancelled.</summary>
    public bool IsCancelled => _cancellation.IsCancellationRequested;

    /// <summary>Gets a value indicating whether the stroke is over: its work has ended, or it was cancelled.</summary>
    [MemberNotNullWhen(false, nameof(History))]
    public bool IsEnded => History is null;

    /// <summary>Adds what the pointer is over now. The place of the last point is not added again.</summary>
    /// <param name="point">The point.</param>
    public void Add(ToolPoint point)
    {
        if (IsEnded || point == _last)
            return;

        _last = point;
        _points.Writer.TryWrite(point);
    }

    /// <summary>Tells the tool that no more points come.</summary>
    public void EndPoints()
        => _points.Writer.TryComplete();

    /// <summary>Ends the stroke with what it has done.</summary>
    public void End()
        => History = null;

    /// <summary>Ends the stroke and has the tool stop.</summary>
    public void Cancel()
    {
        End();

        // What the tool does when it hears of it runs on a thread of its own.
        _ = _cancellation.CancelAsync();
        EndPoints();
    }

    /// <inheritdoc />
    public override IAsyncEnumerable<ToolPoint> ReadAllAsync()
        => ReadAsync(onlyLatest: false);

    /// <inheritdoc />
    public override IAsyncEnumerable<ToolPoint> ReadLatestAsync()
        => ReadAsync(onlyLatest: true);

    private async IAsyncEnumerable<ToolPoint> ReadAsync(bool onlyLatest, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var either = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken, cancellationToken);
        ChannelReader<ToolPoint> reader = _points.Reader;

        while (await reader.WaitToReadAsync(either.Token))
        {
            while (reader.TryRead(out ToolPoint? point))
            {
                while (onlyLatest && reader.TryRead(out ToolPoint? newer))
                    point = newer;

                yield return point;

                either.Token.ThrowIfCancellationRequested();
            }
        }

        // The points end right after the cancel, before the linked token has heard of it.
        CancellationToken.ThrowIfCancellationRequested();
        cancellationToken.ThrowIfCancellationRequested();
    }
}
