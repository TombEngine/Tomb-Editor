#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands.CopyPaste;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib;
using TombLib.LevelData;
using TombLib.Utils;

namespace TombEditor.Commands.Objects;

/// <summary>The placement of a new object by a click of the user, in the 3D view or in a menu over a sector.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="history">The undo history of the level.</param>
/// <param name="objects">Makes objects.</param>
/// <param name="clipboard">Makes the object of the clipboard.</param>
internal sealed class ObjectPlacement(
    LevelSession session,
    ISelectionService selection,
    INotificationService notifications,
    EditorUndoManager history,
    ObjectServices objects,
    LevelClipboard clipboard)
{
    /// <summary>
    /// Creates the object of a placement mode and puts it on a sector. Both are one undo step: the creation can change the level as well, such as a flyby camera that takes a number between
    /// others, or a paste that brings its imported geometry along.
    /// </summary>
    /// <param name="action">The placement mode, which creates the object.</param>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    public void Place(IEditorActionPlace action, Room room, VectorInt2 sector)
    {
        using IDisposable? step = history.BeginObjectStep();

        Place(action.CreateInstance(session.Level, room), room, sector);
    }

    /// <summary>Puts a new object on a sector, or tells why it cannot be there.</summary>
    /// <param name="instance">The object.</param>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    public void Place(ObjectInstance instance, Room room, VectorInt2 sector)
        => CommandRefusedException.ReportOn(notifications, () => objects.Place(room, sector, instance));

    /// <summary>Puts the object of the clipboard on a sector.</summary>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    public void Paste(Room room, VectorInt2 sector)
    {
        if (ClipboardHelper.Get<ObjectClipboardData>() is not { } data)
        {
            notifications.Refuse("Clipboard contains no object data.", PopupType.Error);
            return;
        }

        using IDisposable? step = history.BeginObjectStep();

        if (Make(data) is not { } instance)
        {
            LevelClipboard.TellNoObject(notifications);
            return;
        }

        Place(instance, room, sector);
    }

    /// <summary>Puts the objects of a copy on a sector. Open a step around it, because the copy can bring settings along.</summary>
    /// <param name="data">The copy.</param>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    /// <returns>The objects that are in the room now.</returns>
    /// <exception cref="CommandRefusedException">They cannot be there.</exception>
    public IReadOnlyList<ObjectInstance> Place(ObjectClipboardData data, Room room, VectorInt2 sector)
    {
        if (Make(data) is not { } instance)
            return [];

        objects.Place(room, sector, instance);

        return GetSingle(instance);
    }

    private static IReadOnlyList<ObjectInstance> GetSingle(ObjectInstance instance)
        => instance is ObjectGroup group ? [.. group] : [instance];

    private ObjectInstance? Make(ObjectClipboardData data)
    {
        if (clipboard.MakeObject(data) is not { } instance)
            return null;

        foreach (ImportedGeometryInstance geometry in GetSingle(instance).OfType<ImportedGeometryInstance>())
            UseGeometryOfLevel(session.Level.Settings, geometry);

        return instance;
    }

    // A pasted object brings a geometry of its own; the object shows the one that the level has loaded from the same file, when there is one.
    private static void UseGeometryOfLevel(LevelSettings settings, ImportedGeometryInstance instance)
    {
        // An object whose model was removed from its level has none.
        if (instance.Model is not { } model)
            return;

        string path = settings.MakeAbsolute(model.Info.Path);

        if (settings.ImportedGeometries.FirstOrDefault(geometry => settings.MakeAbsolute(geometry.Info.Path) == path) is { } loaded)
            instance.Model = loaded;
    }

    /// <summary>Adds a flyby camera to a sector. It follows the selected one, which renumbers the cameras after it, in one undo step.</summary>
    /// <param name="room">The room.</param>
    /// <param name="sector">The sector of the room.</param>
    public void AddFlybyCamera(Room room, VectorInt2 sector)
    {
        using IDisposable? step = history.BeginObjectStep();

        CommandRefusedException.ReportOn(notifications, () => objects.Place(room, sector, objects.CreateAfter(AddableObjectKind.FlybyCamera, selection.Object)));
    }
}
