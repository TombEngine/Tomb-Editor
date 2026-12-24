#nullable enable

using System;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Commands.Objects;

/// <summary>The placement of a new object by a click of the user, in the 3D view or in a menu over a sector.</summary>
internal static class ObjectPlacement
{
    /// <summary>
    /// Creates the object of a placement mode and puts it on a sector. Both are one undo step: the creation can change the level as well, such as a flyby camera that takes a number between
    /// others, or a paste that brings its imported geometry along.
    /// </summary>
    /// <param name="editor">The editor.</param>
    /// <param name="action">The placement mode, which creates the object.</param>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    public static void Place(Editor editor, IEditorActionPlace action, Room room, VectorInt2 sector)
    {
        using IDisposable? step = editor.UndoManager.BeginObjectStep();

        EditorActions.PlaceObject(room, sector, action.CreateInstance(editor.Level, room));
    }

    /// <summary>Adds a flyby camera to a sector. It follows the selected one, which renumbers the cameras after it, in one undo step.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    public static void AddFlybyCamera(Editor editor, Room room, VectorInt2 sector)
    {
        using IDisposable? step = editor.UndoManager.BeginObjectStep();

        CommandRefusedException.ReportOn(editor, () => ObjectServices.For(editor).Add(room, sector, AddableObjectKind.FlybyCamera, null, editor.SelectedObject));
    }
}
