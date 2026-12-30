using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombEditor.Extensions;

/// <summary>
/// The 3D view: shows a place of the open level, moves the camera, and tells what lies at a point of the view or in the way of a ray. Nothing of it changes the level. It can be used on any thread.
/// Only Tomb Editor implements it, and a later version can add members.
/// </summary>
/// <remarks>
/// While the user flies through the level or watches the preview of a camera, the view is theirs: nothing is shown or moved then, and the methods that do so answer <see langword="false"/>.
/// </remarks>
/// <example>
/// <code>
/// // Puts an object on the floor below it.
/// if (view.Find(position, -Vector3.UnitY, room) is { } floor)
///     await edits.ApplyAsync(new LevelEdit("Put on the floor", [new ChangeObject(id) { Position = floor.Position }]));
/// </code>
/// </example>
[Experimental(ExperimentalTypes.Tools)]
public interface ILevelView
{
    /// <summary>
    /// Gets the camera as it is now, also in a flight or a preview, or <see langword="null"/> when no level is open. While the view glides to a place that was shown, it is somewhere on the way.
    /// </summary>
    ViewCamera? Camera { get; }

    /// <summary>Gets what the view shows now, its size and where the mouse is in it, or <see langword="null"/> when no level is open.</summary>
    /// <example>
    /// What lies under the mouse:
    /// <code>
    /// ToolPoint? place = view.State?.Pointer is { } pointer ? view.FindAt(pointer) : null;
    /// </code>
    /// </example>
    ViewState? State { get; }

    /// <summary>
    /// Moves the camera at once, for example back to where it was, and selects its room when that is another one than the first selected.
    /// </summary>
    /// <param name="camera">The camera. The distance is kept between 100 and 1000000 units.</param>
    /// <returns><see langword="false"/> when the view is the user's at the moment.</returns>
    /// <exception cref="ArgumentException">A number is not finite, the tilt is beyond straight up or down, or the level does not have the room.</exception>
    /// <exception cref="InvalidOperationException">No level is open.</exception>
    bool SetCamera(ViewCamera camera);

    /// <summary>Selects a room and shows the whole of it, as the command that resets the camera does.</summary>
    /// <param name="room">The room.</param>
    /// <returns><see langword="false"/> when the view is the user's at the moment.</returns>
    /// <exception cref="ArgumentException">The level does not have the room.</exception>
    /// <exception cref="InvalidOperationException">No level is open.</exception>
    bool ShowRoom(RoomId room);

    /// <summary>Selects sectors and aims the camera at their middle, halfway between the floor and the ceiling of the room. The camera keeps its angles and its distance.</summary>
    /// <param name="room">The room.</param>
    /// <param name="sectors">The sectors.</param>
    /// <returns><see langword="false"/> when the view is the user's at the moment.</returns>
    /// <exception cref="ArgumentException">The level does not have the room, or some of the sectors are outside of it.</exception>
    /// <exception cref="InvalidOperationException">No level is open.</exception>
    bool ShowSectors(RoomId room, SectorArea sectors);

    /// <summary>
    /// Selects an object and aims the camera at it, at its own height. One that lies on sectors, such as a trigger, is shown as they are. The camera keeps its angles and its distance.
    /// </summary>
    /// <param name="instance">The object.</param>
    /// <returns><see langword="false"/> when the view is the user's at the moment.</returns>
    /// <exception cref="ArgumentException">The level does not have the object.</exception>
    /// <exception cref="InvalidOperationException">No level is open.</exception>
    bool ShowObject(ObjectId instance);

    /// <summary>Tells what the user sees at a point of the view.</summary>
    /// <param name="point">The point: 0, 0 is the upper left corner of the view and 1, 1 the lower right one.</param>
    /// <param name="targets">What to look for. Something else can hide it.</param>
    /// <returns>What lies there, or <see langword="null"/> for nothing, outside of the view, and while no level is open or the view has no size.</returns>
    ToolPoint? FindAt(Vector2 point, ToolTargets targets = ToolTargets.Sectors | ToolTargets.Objects);

    /// <summary>
    /// Tells what a ray hits first, for example the floor below an object. What the settings of the view hide is not hit, and a surface is hit only from the side that it is seen from.
    /// </summary>
    /// <param name="origin">Where the ray starts in the level, in units.</param>
    /// <param name="direction">Where it goes, in any length but 0.</param>
    /// <param name="room">The only room to look in, which need not be shown, or <see langword="null"/> for those that the view shows, also behind the camera.</param>
    /// <param name="targets">What to look for. Something else can hide it.</param>
    /// <returns>What it hits, or <see langword="null"/> for nothing, and while no level is open.</returns>
    /// <exception cref="ArgumentException">The ray has no direction, a number is not finite, or the level does not have the room.</exception>
    ToolPoint? Find(Vector3 origin, Vector3 direction, RoomId? room = null, ToolTargets targets = ToolTargets.Sectors | ToolTargets.Objects);

    /// <summary>
    /// Tells what each of many rays hits first, as <see cref="Find"/> does for one. All of them see the same level, and it is much faster than one after the other. The view stands still meanwhile, so a
    /// tool asks for some thousands at once at most.
    /// </summary>
    /// <param name="rays">The rays.</param>
    /// <param name="room">The only room to look in, or <see langword="null"/> for those that the view shows.</param>
    /// <param name="targets">What to look for. Something else can hide it.</param>
    /// <returns>What each ray hits, in the order of the rays, with <see langword="null"/> for one that hits nothing, and for all while no level is open.</returns>
    /// <exception cref="ArgumentException">A ray has no direction, a number is not finite, or the level does not have the room.</exception>
    IReadOnlyList<ToolPoint?> FindAll(IReadOnlyList<ViewRay> rays, RoomId? room = null, ToolTargets targets = ToolTargets.Sectors | ToolTargets.Objects);

    /// <summary>
    /// Lights rooms now, in every mode. Outside of the lighting mode the editor lights a changed room only when the user switches to it. The light is no change of the level: nothing of it is undone, and the compiler makes its own.
    /// The editor waits meanwhile, which can take some seconds for many rooms in the best quality.
    /// </summary>
    /// <param name="rooms">The rooms. A flip room is a room of its own.</param>
    /// <param name="inBestQuality">
    /// <see langword="true"/> for the best quality, <see langword="false"/> for the one of the settings of the view. The next change that lights a room uses the settings again.
    /// </param>
    /// <param name="cancellationToken">Cancels the work while it waits for the UI thread.</param>
    /// <returns><see langword="false"/> while no level is open, and while a window is open that the user has to close first, such as the one of a build.</returns>
    /// <exception cref="ArgumentException">The level does not have a room. Then none is lit.</exception>
    /// <exception cref="OperationCanceledException">The work was canceled, or the editor has ended.</exception>
    /// <example>
    /// Lights the selected rooms:
    /// <code>
    /// await view.LightAsync(selection.Current.Rooms);
    /// </code>
    /// </example>
    Task<bool> LightAsync(IReadOnlyCollection<RoomId> rooms, bool inBestQuality = false, CancellationToken cancellationToken = default);

    /// <summary>
    /// Draws a picture of the level on the UI thread, from any place and in any size. The view of the user stays as it is. Each picture is made from nothing, so one of a large level takes a moment.
    /// </summary>
    /// <param name="picture">What to draw.</param>
    /// <param name="cancellationToken">Cancels a picture that waits for the UI thread.</param>
    /// <returns>The picture, without anything see-through, or <see langword="null"/> while no level is open or the view cannot draw.</returns>
    /// <exception cref="ArgumentException">The picture is too small or too large, a number of the camera is wrong as in <see cref="SetCamera"/>, the field of view, the portal depth or the contents cannot be, the mode is the map, or the level does not have a room.</exception>
    /// <exception cref="OperationCanceledException">The picture was canceled, or the editor has ended.</exception>
    /// <example>
    /// A small picture of one room from above, with its light:
    /// <code>
    /// var middle = room.Position + new Vector3(room.Width * 512, 0, room.Length * 512);
    /// ExtensionPicture? small = await view.DrawAsync(new ViewPicture(128, 128)
    /// {
    ///     Camera = new ViewCamera(middle, 0, -90, 1500 * Math.Max(room.Width, room.Length)),
    ///     Rooms = [room.Id],
    ///     Mode = LevelModeKind.Lighting
    /// });
    /// </code>
    /// </example>
    Task<ExtensionPicture?> DrawAsync(ViewPicture picture, CancellationToken cancellationToken = default);
}
