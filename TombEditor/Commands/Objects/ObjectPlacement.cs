#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;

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

        Place(editor, action.CreateInstance(editor.Level, room), room, sector);
    }

    /// <summary>Puts a new object on a sector, or tells why it cannot be there.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object.</param>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    public static void Place(Editor editor, ObjectInstance instance, Room room, VectorInt2 sector)
        => CommandRefusedException.ReportOn(editor, () => ObjectServices.For(editor).Place(room, sector, instance));

    /// <summary>Puts the object of the clipboard on a sector.</summary>
    /// <param name="editor">The editor.</param>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    public static void Paste(Editor editor, Room room, VectorInt2 sector)
    {
        if (ClipboardHelper.Get<ObjectClipboardData>() is not { } data)
        {
            editor.SendMessage("Clipboard contains no object data.", PopupType.Error);
            return;
        }

        using IDisposable? step = editor.UndoManager.BeginObjectStep();

        ObjectInstance instance = data.MergeGetSingleObject(editor);

        if (instance is not ISpatial)
            return;

        IEnumerable<ObjectInstance> pasted = instance is ObjectGroup group ? group : [instance];

        foreach (ImportedGeometryInstance geometry in pasted.OfType<ImportedGeometryInstance>())
            UseGeometryOfLevel(editor.Level.Settings, geometry);

        Place(editor, instance, room, sector);
    }

    // A pasted object brings a geometry of its own; the object shows the one that the level has loaded from the same file, when there is one.
    private static void UseGeometryOfLevel(LevelSettings settings, ImportedGeometryInstance instance)
    {
        string path = settings.MakeAbsolute(instance.Model.Info.Path);

        if (settings.ImportedGeometries.FirstOrDefault(geometry => settings.MakeAbsolute(geometry.Info.Path) == path) is { } loaded)
            instance.Model = loaded;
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
