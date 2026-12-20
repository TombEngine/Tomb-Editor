#nullable enable

using TombEditor.Navigation;

namespace TombEditor.Commands.Navigation;

/// <summary>
/// Asks the 3D view to move its camera to a point and a distance, keeping its angles: the view animates the move when the user turned on the animation of camera relocations.
/// </summary>
/// <param name="focus">Where the camera looks and from how far, in world units.</param>
public sealed class FocusViewEvent(ViewFocus focus) : IEditorCameraEvent
{
    /// <summary>Gets where the camera looks and from how far, in world units.</summary>
    public ViewFocus Focus { get; } = focus;
}
