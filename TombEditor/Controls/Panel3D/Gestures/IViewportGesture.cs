#nullable enable

using System.Drawing;

namespace TombEditor.Controls.Panel3D.Gestures;

/// <summary>
/// What the user does with the left button in the 3D view, from the press to the release. The press makes the gesture; the view holds one at most and passes on to it what the pointer does.
/// </summary>
internal interface IViewportGesture
{
    /// <summary>Does what the press does at once.</summary>
    void Begin();

    /// <summary>The pointer moved while the button is held. This runs for every move, so it creates no objects that a move can do without.</summary>
    /// <param name="location">Where the pointer is, in pixels of the view.</param>
    /// <returns>Whether the view draws a frame at once.</returns>
    bool Move(Point location);

    /// <summary>The button was released.</summary>
    void End();

    /// <summary>The gesture was interrupted, for example because the view lost the focus or the mouse.</summary>
    void Cancel();

    /// <summary>Another tool, another mode or another room was selected while the button is held.</summary>
    /// <returns>Whether the gesture goes on; one that does not has ended itself.</returns>
    bool ChangeTool();
}
