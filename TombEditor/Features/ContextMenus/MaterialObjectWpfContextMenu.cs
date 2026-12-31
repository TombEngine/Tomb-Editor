#nullable enable

using static TombEditor.Features.ContextMenus.WpfContextMenuHelper;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TombEditor.Commands;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands.Objects;
using TombEditor.Composition;
using TombEditor.Documents;
using TombEditor.ExtensionHosting;
using TombEditor.Extensions;
using TombEditor.Features.Dialogs.ReplaceObject;
using TombEditor.Features.DockableViews;
using TombEditor.Navigation;
using TombEditor.Notifications;
using TombEditor.Objects;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombEditor.Viewport;
using TombLib.LevelData;
using TombLib.Services;

namespace TombEditor.Features.ContextMenus;

/// <summary>The menu of an object of the 3D view.</summary>
/// <param name="selection">The selection of the open level.</param>
/// <param name="document">The document of the open level.</param>
/// <param name="undo">The undo history of the open level.</param>
/// <param name="notifications">Tells the user that nothing was copied.</param>
/// <param name="objects">Selects objects.</param>
/// <param name="objectCommands">Renames and moves objects.</param>
/// <param name="clipboard">The object of the clipboard.</param>
/// <param name="deletion">Deletes objects.</param>
/// <param name="diagonals">The diagonals of ghost blocks.</param>
/// <param name="transforms">Turns and scales objects.</param>
/// <param name="navigation">Goes to the rooms of the open level.</param>
/// <param name="camera">The requests to the 3D view.</param>
/// <param name="windows">Opens tool windows.</param>
/// <param name="actions">Runs interactive commands and opens the window of an object.</param>
/// <param name="extensions">Adds the commands of the extensions, or <see langword="null"/> without them.</param>
internal sealed class MaterialObjectWpfContextMenu(
    ICurrent<ISelectionService> selection,
    ICurrent<ILevelDocument> document,
    ICurrent<EditorUndoManager> undo,
    INotificationService notifications,
    ICurrent<ObjectSelectionCommands> objects,
    ICurrent<ObjectInteractiveCommands> objectCommands,
    ObjectClipboard clipboard,
    ICurrent<ObjectDeletionCommands> deletion,
    ICurrent<GhostBlockDiagonalCommands> diagonals,
    ICurrent<ObjectTransforms> transforms,
    ICurrent<RoomNavigation> navigation,
    ICameraRequests camera,
    ToolWindows windows,
    IPanelActions actions,
    ExtensionMenuItems? extensions = null)
{
    public ContextMenu Show(IWindowOwner owner,
                            ObjectInstance targetObject,
                            UIElement? target)
    {
        var menu = new ContextMenu();

        // ----- ScriptID / rename (TombEngine + NG only) -----------------
        if (targetObject is IHasScriptID hasScriptId)
        {
            if (document.Value.Level.Settings.Engine.Objects.HasScriptIds && targetObject == selection.Value.Object)
            {
                var startString = hasScriptId.ScriptId.HasValue
                    ? "(ScriptID = " + hasScriptId.ScriptId + ") Copy "
                    : "Assign and copy ";
                menu.Items.Add(Item(startString + "script ID to clipboard", null,
                    () => actions.GetCommand("AssignAndClipboardScriptId").Execute(null)));
                menu.Items.Add(Sep());
            }

            if (targetObject is IHasLuaName luaTarget && luaTarget.SupportsLuaName())
                menu.Items.Add(Item("Rename object", "General/edit",
                    () => objectCommands.Value.Rename(targetObject, owner)));
        }

        if (targetObject is not (LightInstance or GhostBlockInstance))
            menu.Items.Add(Item("Edit object", "General/edit",
                () => actions.EditObject(targetObject, owner)));

        if (targetObject is FlybyCameraInstance flyby)
            menu.Items.Add(Item("Preview flyby sequence", "Objects/movie_projector",
                () => camera.ToggleCameraPreview(true, flyby)));

        if (targetObject is CameraInstance cam)
            menu.Items.Add(Item("Preview camera", "Objects/movie_projector",
                () => camera.ToggleCameraPreview(true, cam)));

        menu.Items.Add(Item("Copy",   "General/copy_link",     () => clipboard.Copy(targetObject)));
        menu.Items.Add(Item("Clone",  "Actions/rubber_stamp",  () => objects.Value.Stamp(targetObject)));
        menu.Items.Add(Item("Delete", "Toolbox/Eraser",        () => deletion.Value.Delete([targetObject], owner)));
        menu.Items.Add(Item("Bookmark object", null,           () => objects.Value.Bookmark(targetObject)));

        if (targetObject is IReplaceable)
            menu.Items.Add(Item("Replace object...", null,
                () =>
                {
                    selection.Value.SelectObject(targetObject);
                    windows.ShowOrActivate(() => windows.Create<ReplaceObjectWindowViewModel>(true), owner);
                }));

        AppendSeparatorIfNeeded(menu);

        // ----- Static-mesh merge --------------------------------------
        if (targetObject is StaticInstance stat)
        {
            bool isMerged = document.Value.Level.Settings.AutoStaticMeshMergeContainsStaticMesh(
                document.Value.Level.Settings.WadTryGetStatic(stat.WadObjectId));

            menu.Items.Add(Item("Merge into room geometry", null,
                () =>
                {
                    if (!isMerged)
                        document.Value.Level.Settings.AutoStaticMeshMerges.Add(
                            new AutoStaticMeshMergeEntry(stat.WadObjectId.TypeId, true, false, false, false, document.Value.Level.Settings));
                    else
                        document.Value.Level.Settings.AutoStaticMeshMerges.RemoveAll(item => item.meshId == stat.WadObjectId.TypeId);
                    document.Value.AnnounceMergedStaticsChange();
                },
                isChecked: isMerged));
        }

        // ----- Imported geometry --------------------------------------
        if (targetObject is ImportedGeometryInstance geo)
        {
            menu.Items.Add(Item("Hide in editor", "General/Invisible",
                () =>
                {
                    geo.Hidden = !geo.Hidden;
                    document.Value.AnnounceObjectChange(geo, ObjectChangeType.Change);
                },
                isChecked: geo.Hidden));

            menu.Items.Add(Item("Reload imported geometry", "Actions/refresh",
                () =>
                {
                    document.Value.Level.Settings.ImportedGeometryUpdate(geo.Model, geo.Model.Info);
                    document.Value.AnnounceLoadedImportedGeometriesChange();
                },
                enabled: geo.Model is not null));
        }

        // ----- Ghost block diagonal -----------------------------------
        if (targetObject is GhostBlockInstance ghostBlock)
            AddDiagonalItems(menu, ghostBlock);

        // ----- Position-based actions ---------------------------------
        if (targetObject is PositionBasedObjectInstance pos)
        {
            AppendSeparatorIfNeeded(menu);

            menu.Items.Add(Item("Select floor below current object", null,
                () => objects.Value.SelectFloorBelow(pos)));

            if (targetObject.Room != selection.Value.Room)
                menu.Items.Add(Item("Move object to current room", null,
                    () => objectCommands.Value.MoveToRoom(pos, selection.Value.Room!)));

            menu.Items.Add(Item("Edit object transform", null,
                () => actions.GetCommand("EditObjectTransform").Execute(null)));

            menu.Items.Add(Item("Copy position to clipboard", null,
                () =>
                {
                    var wp = pos.WorldPosition;
                    wp.Y = -wp.Y;
                    ClipboardHelper.TryCopyText(notifications, wp.ToString().Trim('<', '>'));
                }));
        }

        if (targetObject is PositionAndScriptBasedObjectInstance luaObject && luaObject.SupportsLuaName())
        {
            menu.Items.Add(Item("Copy Lua name to clipboard", null,
                () =>
                {
                    LuaNamesUndoInstance.GenerateMissing(undo.Value, luaObject);
                    ClipboardHelper.TryCopyText(notifications, luaObject.LuaName);
                }));
        }

        // ----- Rotation reset -----------------------------------------
        if (targetObject is PositionBasedObjectInstance posR
            && (targetObject is IRotateableY || targetObject is IRotateableYX || targetObject is IRotateableYXRoll))
        {
            menu.Items.Add(Item("Reset rotation (all axes)", "Actions/center_direction",
                () => transforms.Value.ResetRotation(posR)));

            if (targetObject is IRotateableY ry && ry.RotationY != 0.0f)
                menu.Items.Add(Item("Reset rotation (Y axis)", null,
                    () => transforms.Value.ResetRotation(posR, RotationAxis.Y)));

            if (targetObject is IRotateableYX ryx && ryx.RotationX != 0.0f)
                menu.Items.Add(Item("Reset rotation (X axis)", null,
                    () => transforms.Value.ResetRotation(posR, RotationAxis.X)));

            if (targetObject is IRotateableYXRoll ryxr && ryxr.Roll != 0.0f)
                menu.Items.Add(Item("Reset rotation (Roll axis)", null,
                    () => transforms.Value.ResetRotation(posR, RotationAxis.Roll)));
        }

        // ----- Scale reset --------------------------------------------
        bool scaled = (targetObject is IScaleable scaleable && scaleable.Scale != scaleable.DefaultScale)
            || (targetObject is ISizeable sizeable && sizeable.Size != sizeable.DefaultSize);

        if (targetObject is PositionBasedObjectInstance posS && scaled)
        {
            menu.Items.Add(Item("Reset scale", null,
                () => transforms.Value.ResetScale(posS)));
        }

        // ----- Triggers pointing at this object -----------------------
        var triggers = document.Value.Level.GetAllTriggersPointingToObject(targetObject);
        if (triggers.Count != 0)
        {
            AppendSeparatorIfNeeded(menu);
            foreach (var trigger in triggers)
            {
                menu.Items.Add(Item("Trigger in room " + trigger.Room.Name, null,
                    () =>
                    {
                        navigation.Value.SelectRoom(trigger.Room);
                        camera.MoveCameraToSector(trigger.Area.Start);
                        selection.Value.SelectSectors(new SectorSelection { Region = trigger.Area });
                    }));
            }
        }

        // Trim a trailing separator if the conditional branches left one.
        while (menu.Items.Count > 0 && menu.Items[menu.Items.Count - 1] is Separator)
            menu.Items.RemoveAt(menu.Items.Count - 1);

        if (targetObject.Room is { } room)
            extensions?.AddTo(menu, LevelMenus.Object, selection.Value.GetSingleObjects().Contains(targetObject) ? null : new ClickedPart(room, targetObject));

        Open(menu, target);
        return menu;
    }

    private void AddDiagonalItems(ContextMenu menu, GhostBlockInstance ghostBlock)
    {
        IReadOnlyList<GhostBlockInstance> targets = diagonals.Value.GetTargets(ghostBlock);
        bool canSet = targets.Any(static target => !target.Sector.IsAnyWall);
        bool hasDiagonal = targets.Any(static target => target.HasDiagonal);

        AppendSeparatorIfNeeded(menu);

        menu.Items.Add(Item("Diagonal floor step", "Sectortype/StepFloor_1",
            () => diagonals.Value.Set(targets, DiagonalTarget.FloorStep), enabled: canSet));
        menu.Items.Add(Item("Diagonal ceiling step", "Sectortype/StepCeiling",
            () => diagonals.Value.Set(targets, DiagonalTarget.CeilingStep), enabled: canSet));
        menu.Items.Add(Item("Diagonal wall", "Sectortype/DiagonalWall2",
            () => diagonals.Value.Set(targets, DiagonalTarget.Wall), enabled: canSet));
        menu.Items.Add(Item("Turn diagonal", null,
            () => diagonals.Value.Turn(targets), enabled: hasDiagonal));
        menu.Items.Add(Item("Remove diagonal", null,
            () => diagonals.Value.Remove(targets), enabled: hasDiagonal));
    }

    private static void AppendSeparatorIfNeeded(ContextMenu menu)
    {
        if (menu.Items.Count == 0) return;
        if (menu.Items[menu.Items.Count - 1] is Separator) return;
        menu.Items.Add(Sep());
    }
}
