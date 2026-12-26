using TombEditor.FlybyCameras;
using TombEditor.Navigation;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;

namespace TombEditor.Viewport;

/// <summary>
/// The requests that move the camera of the 3D view or change how it looks: one way, carried out by the view at once. The 3D view implements them and attaches itself to
/// <see cref="CameraRequests"/>, which the rest of the editor calls; while no view is attached (before the main window opens, or in a test), a request does nothing.
/// </summary>
/// <remarks>
/// The fly mode and the preview that a request starts or ends are state of <see cref="IViewportService"/>, which the view updates. The requests are made on the UI thread.
/// </remarks>
public interface ICameraRequests
{
    /// <summary>Gets the camera of the 3D view, or <see langword="null"/> when no view is attached.</summary>
    Camera? ViewCamera { get; }

    /// <summary>Frames a whole room with the camera, leaving the fly mode first.</summary>
    /// <param name="newCamera"><see langword="true"/> to jump with a new camera at the default angles; otherwise the camera keeps its angles and may glide there.</param>
    /// <param name="room">The room, or <see langword="null"/> for the selected room.</param>
    void ResetCamera(bool newCamera = false, Room? room = null);

    /// <summary>Points the camera at the middle of a sector of the selected room, at the height of the middle of the room.</summary>
    /// <param name="sector">The sector, in the coordinates of the selected room.</param>
    void MoveCameraToSector(VectorInt2 sector);

    /// <summary>
    /// Moves the camera to a point and a distance and keeps its angles, leaving the fly mode first; it may glide there. A camera preview stays as it is.
    /// </summary>
    /// <param name="focus">Where the camera looks and from how far, in world units.</param>
    void FocusCamera(ViewFocus focus);

    /// <summary>Lets the camera fly, steered by the keys and the mouse, or ends the flight. The view does not fly during a camera preview.</summary>
    /// <param name="flying"><see langword="true"/> to fly.</param>
    void ToggleFlyMode(bool flying);

    /// <summary>Shows the view of a camera of the level, or ends the preview. The view starts no preview while its camera flies.</summary>
    /// <param name="on"><see langword="true"/> to start the preview.</param>
    /// <param name="camera">
    /// The camera whose view to show, or <see langword="null"/> for a preview that its caller feeds frame by frame. A flyby camera starts no preview here: the flyby timeline plays
    /// its sequence.
    /// </param>
    void ToggleCameraPreview(bool on, PositionBasedObjectInstance? camera = null);

    /// <summary>Shows what a flyby camera sees in the preview that its caller feeds; without such a preview nothing happens.</summary>
    /// <param name="camera">The flyby camera.</param>
    void ShowPreviewFrame(FlybyCameraInstance camera);

    /// <summary>Shows one frame of a flyby in the preview that its caller feeds; without such a preview nothing happens.</summary>
    /// <param name="frame">The frame.</param>
    void ShowPreviewFrame(FlybyFrameState frame);
}
