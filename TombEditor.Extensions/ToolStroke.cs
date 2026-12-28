using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;

namespace TombEditor.Extensions;

/// <summary>
/// One stroke of a tool, from the press of the mouse button to its release. Only the editor makes it, so a later version can have more members.
/// </summary>
/// <remarks>
/// The points are kept until the tool reads them, so a slow tool lags behind and holds up nothing. It chooses what happens to the points that came meanwhile: <see cref="ReadAllAsync"/> gives each of
/// them, for a tool that paints, and <see cref="ReadLatestAsync"/> leaves out all but the last one, for a tool that only shows where the mouse is.
/// <para>
/// A test cannot make a stroke. To test the work of a tool, put it into a method of your own that takes what it needs of the stroke, such as the points and the token, and give that method points that
/// the test has made:
/// </para>
/// <code>
/// private Task PaintAsync(ToolStroke stroke)
///     =&gt; PaintAsync(stroke.ReadAllAsync(), stroke.CancellationToken);
///
/// internal async Task PaintAsync(IAsyncEnumerable&lt;ToolPoint&gt; points, CancellationToken cancellationToken)
/// </code>
/// </remarks>
[Experimental(ExperimentalTypes.Tools)]
public abstract class ToolStroke
{
    internal ToolStroke()
    { }

    /// <summary>Gets what was pressed.</summary>
    public abstract ToolPoint Press { get; }

    /// <summary>Gets the shape that the tool had at the press. The stroke keeps it.</summary>
    public abstract ToolShape? Shape { get; }

    /// <summary>
    /// Gets the token that is cancelled when the stroke is cancelled. A tool that works long hands it on or looks at it. The editor does not wait for a tool that does not.
    /// </summary>
    public abstract CancellationToken CancellationToken { get; }

    /// <summary>
    /// Reads the points of the stroke, the press first. The end comes after the last point before the release.
    /// </summary>
    /// <returns>The points in their order. Each is given once, also when both methods read. The reading throws an <see cref="System.OperationCanceledException"/> when the stroke is cancelled.</returns>
    public abstract IAsyncEnumerable<ToolPoint> ReadAllAsync();

    /// <summary>
    /// Reads the points of the stroke as <see cref="ReadAllAsync"/> does, without those that a newer one has overtaken. The last point of the stroke is always among them.
    /// </summary>
    /// <returns>The points in their order.</returns>
    public abstract IAsyncEnumerable<ToolPoint> ReadLatestAsync();
}
