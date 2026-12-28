#nullable enable

using System;
using System.Drawing;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;

namespace TombEditor.Controls.Panel3D.Gestures;

/// <summary>
/// The stroke of a tool of an extension: it hands on what the pointer is over. The tool works on a thread of its own, so no move waits for it.
/// </summary>
/// <param name="strokes">Runs the strokes.</param>
/// <param name="tool">The tool.</param>
/// <param name="press">What was pressed.</param>
/// <param name="point">Finds what is under the pointer, or nothing that the tool works on.</param>
/// <param name="isChosen">Tells whether the tool is still chosen and its room selected.</param>
internal sealed class ExtensionToolGesture(ToolStrokes strokes, ExtensionTool tool, ToolPoint press, Func<Point, ToolPoint?> point, Func<bool> isChosen) : IViewportGesture
{
    private RunningStroke? _stroke;

    /// <inheritdoc/>
    public void Begin()
        => _stroke = strokes.Begin(tool, press);

    /// <inheritdoc/>
    public bool Move(Point location)
    {
        if (_stroke is { IsEnded: false } stroke && point(location) is { } next)
            stroke.Add(next);

        return false;
    }

    /// <inheritdoc/>
    public void End()
    {
        if (_stroke is { } stroke)
            strokes.Release(stroke);
    }

    /// <inheritdoc/>
    public void Cancel()
    {
        if (_stroke is { } stroke)
            strokes.Cancel(stroke);
    }

    /// <inheritdoc/>
    public bool ChangeTool()
    {
        if (isChosen())
            return true;

        End();
        return false;
    }
}
