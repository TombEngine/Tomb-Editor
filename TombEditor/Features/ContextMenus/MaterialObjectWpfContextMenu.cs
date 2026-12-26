#nullable enable

using Clipboard = System.Windows.Clipboard;
using static TombEditor.Features.ContextMenus.WpfContextMenuHelper;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using TombEditor.Commands;
using TombEditor.Commands.CopyPaste;
using TombEditor.Commands.Objects;
using TombEditor.Composition;
using TombEditor.Features.Dialogs;
using TombEditor.Features.Dialogs.ReplaceObject;
using TombEditor.Objects;
using TombLib.LevelData;
using TombLib.Services;

namespace TombEditor.Features.ContextMenus;

internal static class MaterialObjectWpfContextMenu
{
    public static ContextMenu Show(Editor editor, IWindowOwner owner,
                                   ObjectInstance targetObject,
                                   UIElement? target)
    {
        var menu = new ContextMenu();

        // ----- ScriptID / rename (TombEngine + NG only) -----------------
        if (targetObject is IHasScriptID hasScriptId)
        {
            if (editor.Level.Settings.Engine.Objects.HasScriptIds && targetObject == editor.SelectedObject)
            {
                var startString = hasScriptId.ScriptId.HasValue
                    ? "(ScriptID = " + hasScriptId.ScriptId + ") Copy "
                    : "Assign and copy ";
                menu.Items.Add(Item(startString + "script ID to clipboard", null,
                    () => HostedCommands.GetCommand("AssignAndClipboardScriptId", editor).Execute(null)));
                menu.Items.Add(Sep());
            }

            if (targetObject is IHasLuaName luaTarget && luaTarget.SupportsLuaName())
                menu.Items.Add(Item("Rename object", "General/edit",
                    () => ObjectInteractiveCommands.Rename(editor, targetObject, owner)));
        }

        if (targetObject is not (LightInstance or GhostBlockInstance))
            menu.Items.Add(Item("Edit object", "General/edit",
                () => editor.Service<ObjectWindows>().Edit(targetObject, owner)));

        if (targetObject is FlybyCameraInstance flyby)
            menu.Items.Add(Item("Preview flyby sequence", "Objects/movie_projector",
                () => editor.ToggleCameraPreview(true, flyby)));

        if (targetObject is CameraInstance cam)
            menu.Items.Add(Item("Preview camera", "Objects/movie_projector",
                () => editor.ToggleCameraPreview(true, cam)));

        menu.Items.Add(Item("Copy",   "General/copy_link",     () => ClipboardInteractiveCommands.TryCopyObject(editor, targetObject)));
        menu.Items.Add(Item("Clone",  "Actions/rubber_stamp",  () => ObjectInteractiveCommands.Stamp(editor, targetObject)));
        menu.Items.Add(Item("Delete", "Toolbox/Eraser",        () => ObjectDeletionCommands.Delete(editor, [targetObject], owner)));
        menu.Items.Add(Item("Bookmark object", null,           () => ObjectInteractiveCommands.Bookmark(editor, targetObject)));

        if (targetObject is IReplaceable)
            menu.Items.Add(Item("Replace object...", null,
                () =>
                {
                    editor.SelectedObject = targetObject;
                    ToolWindows windows = editor.Service<ToolWindows>();

                    windows.ShowOrActivate(() => windows.Create<ReplaceObjectWindowViewModel>(true), owner);
                }));

        AppendSeparatorIfNeeded(menu);

        // ----- Static-mesh merge --------------------------------------
        if (targetObject is StaticInstance stat)
        {
            bool isMerged = editor.Level.Settings.AutoStaticMeshMergeContainsStaticMesh(
                editor.Level.Settings.WadTryGetStatic(stat.WadObjectId));

            menu.Items.Add(Item("Merge into room geometry", null,
                () =>
                {
                    if (!isMerged)
                        editor.Level.Settings.AutoStaticMeshMerges.Add(
                            new AutoStaticMeshMergeEntry(stat.WadObjectId.TypeId, true, false, false, false, editor.Level.Settings));
                    else
                        editor.Level.Settings.AutoStaticMeshMerges.RemoveAll(item => item.meshId == stat.WadObjectId.TypeId);
                    editor.MergedStaticsChange();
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
                    editor.ObjectChange(geo, ObjectChangeType.Change);
                },
                isChecked: geo.Hidden));

            menu.Items.Add(Item("Reload imported geometry", "Actions/refresh",
                () =>
                {
                    editor.Level.Settings.ImportedGeometryUpdate(geo.Model, geo.Model.Info);
                    editor.LoadedImportedGeometriesChange();
                }));
        }

        // ----- Ghost block diagonal -----------------------------------
        if (targetObject is GhostBlockInstance ghostBlock)
            AddDiagonalItems(menu, editor, ghostBlock);

        // ----- Position-based actions ---------------------------------
        if (targetObject is PositionBasedObjectInstance pos)
        {
            AppendSeparatorIfNeeded(menu);

            menu.Items.Add(Item("Select floor below current object", null,
                () => ObjectInteractiveCommands.SelectFloorBelow(editor, pos)));

            if (targetObject.Room != editor.SelectedRoom)
                menu.Items.Add(Item("Move object to current room", null,
                    () => ObjectInteractiveCommands.MoveToRoom(editor, pos, editor.SelectedRoom)));

            menu.Items.Add(Item("Edit object transform", null,
                () => HostedCommands.GetCommand("EditObjectTransform", editor).Execute(null)));

            menu.Items.Add(Item("Copy position to clipboard", null,
                () =>
                {
                    var wp = pos.WorldPosition;
                    wp.Y = -wp.Y;
                    Clipboard.SetText(wp.ToString().Trim('<', '>'));
                }));
        }

        if (targetObject is PositionAndScriptBasedObjectInstance luaObject && luaObject.SupportsLuaName())
        {
            menu.Items.Add(Item("Copy Lua name to clipboard", null,
                () =>
                {
                    LuaNamesUndoInstance.GenerateMissing(editor, luaObject);
                    Clipboard.SetText(luaObject.LuaName);
                }));
        }

        // ----- Rotation reset -----------------------------------------
        if (targetObject is PositionBasedObjectInstance posR
            && (targetObject is IRotateableY || targetObject is IRotateableYX || targetObject is IRotateableYXRoll))
        {
            menu.Items.Add(Item("Reset rotation (all axes)", "Actions/center_direction",
                () => editor.Service<ObjectTransforms>().ResetRotation(posR)));

            if (targetObject is IRotateableY ry && ry.RotationY != 0.0f)
                menu.Items.Add(Item("Reset rotation (Y axis)", null,
                    () => editor.Service<ObjectTransforms>().ResetRotation(posR, RotationAxis.Y)));

            if (targetObject is IRotateableYX ryx && ryx.RotationX != 0.0f)
                menu.Items.Add(Item("Reset rotation (X axis)", null,
                    () => editor.Service<ObjectTransforms>().ResetRotation(posR, RotationAxis.X)));

            if (targetObject is IRotateableYXRoll ryxr && ryxr.Roll != 0.0f)
                menu.Items.Add(Item("Reset rotation (Roll axis)", null,
                    () => editor.Service<ObjectTransforms>().ResetRotation(posR, RotationAxis.Roll)));
        }

        // ----- Scale reset --------------------------------------------
        bool scaled = (targetObject is IScaleable scaleable && scaleable.Scale != scaleable.DefaultScale)
            || (targetObject is ISizeable sizeable && sizeable.Size != sizeable.DefaultSize);

        if (targetObject is PositionBasedObjectInstance posS && scaled)
        {
            menu.Items.Add(Item("Reset scale", null,
                () => editor.Service<ObjectTransforms>().ResetScale(posS)));
        }

        // ----- Triggers pointing at this object -----------------------
        var triggers = editor.Level.GetAllTriggersPointingToObject(targetObject);
        if (triggers.Count != 0)
        {
            AppendSeparatorIfNeeded(menu);
            foreach (var trigger in triggers)
            {
                menu.Items.Add(Item("Trigger in room " + trigger.Room.Name, null,
                    () =>
                    {
                        editor.SelectRoom(trigger.Room);
                        editor.MoveCameraToSector(trigger.Area.Start);
                        editor.SelectedSectors = new SectorSelection { Region = trigger.Area };
                    }));
            }
        }

        // Trim a trailing separator if the conditional branches left one.
        while (menu.Items.Count > 0 && menu.Items[menu.Items.Count - 1] is Separator)
            menu.Items.RemoveAt(menu.Items.Count - 1);

        Open(menu, target);
        return menu;
    }

    private static void AddDiagonalItems(ContextMenu menu, Editor editor, GhostBlockInstance ghostBlock)
    {
        IReadOnlyList<GhostBlockInstance> targets = GhostBlockDiagonalCommands.GetTargets(editor, ghostBlock);
        bool canSet = targets.Any(static target => !target.Sector.IsAnyWall);
        bool hasDiagonal = targets.Any(static target => target.HasDiagonal);

        AppendSeparatorIfNeeded(menu);

        menu.Items.Add(Item("Diagonal floor step", "Sectortype/StepFloor_1",
            () => GhostBlockDiagonalCommands.Set(editor, targets, DiagonalTarget.FloorStep), enabled: canSet));
        menu.Items.Add(Item("Diagonal ceiling step", "Sectortype/StepCeiling",
            () => GhostBlockDiagonalCommands.Set(editor, targets, DiagonalTarget.CeilingStep), enabled: canSet));
        menu.Items.Add(Item("Diagonal wall", "Sectortype/DiagonalWall2",
            () => GhostBlockDiagonalCommands.Set(editor, targets, DiagonalTarget.Wall), enabled: canSet));
        menu.Items.Add(Item("Turn diagonal", null,
            () => GhostBlockDiagonalCommands.Turn(editor, targets), enabled: hasDiagonal));
        menu.Items.Add(Item("Remove diagonal", null,
            () => GhostBlockDiagonalCommands.Remove(editor, targets), enabled: hasDiagonal));
    }

    private static void AppendSeparatorIfNeeded(ContextMenu menu)
    {
        if (menu.Items.Count == 0) return;
        if (menu.Items[menu.Items.Count - 1] is Separator) return;
        menu.Items.Add(Sep());
    }
}
