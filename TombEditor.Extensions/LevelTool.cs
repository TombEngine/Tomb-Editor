using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;

namespace TombEditor.Extensions;

/// <summary>
/// A tool for the left mouse button in the 3D view, described as plain data.
/// </summary>
/// <param name="Name">The name of the tool, which is also the one of its command (<see cref="TombLib.Extensions.ExtensionCommand.Name"/>).</param>
/// <param name="Title">The title that the user sees. The undo step of a stroke has it too.</param>
/// <param name="WorkAsync">
/// Does the work of one stroke, from the press of the button on. It runs away from the UI thread, so the view goes on whatever it does. The strokes come one after the other: the next one waits until
/// the work of the one before has ended.
/// </param>
/// <remarks>
/// <para>
/// A stroke can go on after the button was released, for example when the tool still works on the last moves. The user cancels it with Escape. While the button is held, it is also cancelled when the
/// view loses the mouse or the focus. Another tool or another mode ends the stroke like a release, and another level cancels all strokes.
/// </para>
/// <para>
/// Without <see cref="AllRooms"/>, another selected room ends the stroke in the same way, and the editor selects one when the tool deletes the room that it works in: no more points come, and the edits
/// after that one are refused until the user releases the button. Such a tool makes all its changes in the edit that deletes the room, or works in all rooms.
/// </para>
/// <para>
/// What the work changes with <see cref="ILevelEdits"/> is one undo step, and cancelling the stroke takes it back at once. An edit that comes after that is cancelled too. The step ends before the work
/// does when something else changes the level, the user saves it, or a window opens that blocks undo, such as the event set editor: what the tool has changed until then stays, and the edits that still
/// come are refused. Edits are also refused while a command runs, a window is open over the main one, or the user drags something else with the left button after the release, but the step goes on.
/// </para>
/// <para>
/// When the work throws an exception, the user is told and the changes of the stroke are taken back. They stay as an undo step when the level cannot be changed at that moment, because a window is open
/// over the main one, a command runs, or the user drags something. An <see cref="OperationCanceledException"/> does the same without a message: the tool gave up the stroke by itself.
/// </para>
/// <para>
/// A tool that changes sectors makes an edit for each point of the stroke: <see cref="ToolPoint.Face"/> is the face to paint, and <see cref="ToolPoint.Area"/> has the sectors of a patch. All these edits
/// are the one step too. The stroke can come back to a sector that it has changed, so read the sectors for each point (<see cref="IOpenLevel.ReadSectorsAsync"/>) when the new heights depend on the old ones.
/// </para>
/// </remarks>
/// <example>
/// The work of a tool that paints the faces under the mouse with the texture that the user has picked:
/// <code>
/// private async Task PaintAsync(ToolStroke stroke)
/// {
///     await foreach (ToolPoint point in stroke.ReadAllAsync())
///     {
///         if (point.Face is not { } face)
///             continue;
///
///         var change = new ChangeSector(point.Room, point.SectorX, point.SectorZ) { Textures = [new FaceTexture(face, picks.Texture)] };
///
///         await edits.ApplyAsync(new LevelEdit("Paint", [change]));
///     }
/// }
/// </code>
/// </example>
[Experimental(ExperimentalTypes.Tools)]
public sealed record LevelTool(string Name, string Title, Func<ToolStroke, Task> WorkAsync)
{
    /// <summary>Gets one sentence about what the tool does.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>
    /// Gets the icon as the path of a PNG file inside the folder of the extension, or <see langword="null"/> for the common icon of extensions (<see cref="TombLib.Extensions.ExtensionCommand.Icon"/>).
    /// </summary>
    public string? Icon { get; init; }

    /// <summary>Gets what the tool works on. A press on something else begins no stroke, and the moves over it are left out.</summary>
    public ToolTargets Targets { get; init; } = ToolTargets.Sectors;

    /// <summary>
    /// Gets whether the tool works in all rooms that are shown. Otherwise it works in the selected room, and a press in another room selects that room first when the user has turned that on for the
    /// tools of the editor.
    /// </summary>
    public bool AllRooms { get; init; }

    /// <summary>
    /// Gets a value indicating whether a stroke keeps what was pressed: all its points name the same place, and only <see cref="ToolPoint.Ray"/> and <see cref="ToolPoint.HeldKeys"/> follow the mouse, also where nothing
    /// is under it. For a tool that pulls something, such as a height or a lamp along its wall. Otherwise each point is what is under the mouse, which can be what the tool itself has just moved there.
    /// </summary>
    public bool KeepsPress { get; init; }

    /// <summary>
    /// Gets the shape that the tool begins with, or <see langword="null"/> for a tool that works at one place and draws nothing. The shapes lie on sectors, so <see cref="Targets"/> of a tool with one is
    /// <see cref="ToolTargets.Sectors"/> alone, and a tool with a <see cref="SectorPatch"/> works only in the selected room. <see cref="ILevelTools.SetShape"/> changes it.
    /// </summary>
    public ToolShape? Shape { get; init; }
}

/// <summary>
/// What a tool works on, or a search in the 3D view looks for. A later version can add some.
/// </summary>
/// <remarks>
/// Added faces are hit where the view shows them. The geometry mode shows the faces of the sectors, which are what collides, and so does the object mode while its textures are off.
/// The holes of a texture count as the face, for sectors and for added faces: a click between the leaves of a plant hits the plant.
/// </remarks>
[Experimental(ExperimentalTypes.Tools)]
[Flags]
public enum ToolTargets
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>
    /// The floors, ceilings and walls of the sectors as they are drawn: where a set of added faces covers one (<see cref="AddedFaces.CoversFace"/>), that set is hit. Without <see cref="Objects"/> the tool
    /// works through the objects that stand before them.
    /// </summary>
    Sectors = 1,

    /// <summary>The objects. A sector before an object hides it.</summary>
    Objects = 2,

    /// <summary>
    /// The sets of added faces that cover no face, such as plants and cables. Without it the tool works through them. At one place an added face
    /// is hit before the one of the sector, and of two added ones in one room the one that the view draws later: on one face the set
    /// that was added later, where a set that is replaced keeps its place.
    /// </summary>
    AddedFaces = 4
}
