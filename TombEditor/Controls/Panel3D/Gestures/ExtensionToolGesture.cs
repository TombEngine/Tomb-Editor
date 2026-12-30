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
/// <param name="shape">The shape of the tool, which the stroke keeps, or <see langword="null"/>.</param>
/// <param name="press">What was pressed.</param>
/// <param name="point">Finds what is under the pointer, or nothing that the tool works on.</param>
/// <param name="isChosen">Tells whether the tool is still chosen and its room selected.</param>
internal class ExtensionToolGesture(
    ToolStrokes strokes,
    ExtensionTool tool,
    ToolShape? shape,
    ToolPoint press,
    Func<Point, ToolPoint?> point,
    Func<bool> isChosen) : IViewportGesture
{
    private RunningStroke? _stroke;

    /// <summary>Gets the shape that the view draws while the stroke runs, or <see langword="null"/>.</summary>
    public ToolShape? Shape => shape;

    /// <inheritdoc/>
    public virtual void Begin()
        => _stroke = strokes.Begin(tool, shape, press);

    /// <inheritdoc/>
    public bool Move(Point location)
    {
        if (_stroke is not { IsEnded: false } stroke || Find(location) is not { } next)
            return false;

        stroke.Add(next);

        // The shape of a tool that keeps the press stays where it is.
        return shape is not null && !tool.Tool.KeepsPress;
    }

    /// <inheritdoc/>
    public virtual void End()
    {
        if (_stroke is { } stroke)
            strokes.Release(stroke);
    }

    /// <inheritdoc/>
    public virtual void Cancel()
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

    /// <summary>Finds what the tool gets for a place of the pointer.</summary>
    /// <param name="location">Where the pointer is, in pixels of the view.</param>
    /// <returns>The point, or <see langword="null"/> when the tool gets none.</returns>
    protected virtual ToolPoint? Find(Point location)
        => point(location);
}
