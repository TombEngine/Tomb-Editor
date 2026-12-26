#nullable enable

using Keys = TombLib.Input.EditorKey;
using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Features.Dialogs.Camera;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Features.Dialogs.Memo;
using TombEditor.Features.Dialogs.Moveable;
using TombEditor.Features.Dialogs.Sink;
using TombEditor.Features.Dialogs.SoundSource;
using TombEditor.Features.Dialogs.Sprite;
using TombEditor.Features.Dialogs.Static;
using TombEditor.Features.Dialogs.Trigger;
using TombEditor.Notifications;
using TombEditor.Selection;
using TombEditor.Sessions;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF.Input;

namespace TombEditor.Features.Dialogs;

/// <summary>Opens the window, or the color picker, in which the user edits an object of the level.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="selection">The selection of the user.</param>
/// <param name="notifications">Shows messages to the user.</param>
/// <param name="colors">Opens the color picker of an object.</param>
/// <param name="editing">Edits an object in its window.</param>
/// <param name="flybyCameras">Edits flyby cameras in their window.</param>
/// <param name="triggers">Edits triggers in their window.</param>
/// <param name="eventSets">Opens the event set editor.</param>
internal sealed class ObjectWindows(
    LevelSession session,
    ISelectionService selection,
    INotificationService notifications,
    ObjectColorPicking colors,
    ObjectWindowEditing editing,
    FlybyCameraEditing flybyCameras,
    TriggerDialog triggers,
    EventSetEditorTool eventSets)
{
    /// <summary>Lets the user edit the selected object.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    public void EditSelected(IWindowOwner? owner)
    {
        if (selection.Object is { } selected)
            Edit(selected, owner);
    }

    /// <summary>
    /// Lets the user edit an object. Ctrl opens the color picker of an object that has a window as well. An object that has neither is left alone, and one that the engine of the level does not have
    /// is refused with a message.
    /// </summary>
    /// <param name="instance">The object.</param>
    /// <param name="owner">The window that owns the dialogs.</param>
    public void Edit(ObjectInstance instance, IWindowOwner? owner)
    {
        ObjectRules rules = session.Level.Settings.Engine.Objects;
        bool wantsColor = KeyboardState.ModifierKeys.HasFlag(Keys.Control);

        switch (instance)
        {
            case MoveableInstance moveable:
                if (moveable.CanBeColored() && wantsColor)
                    colors.Pick(moveable);
                else
                    editing.Edit<MoveableWindowViewModel>(moveable, owner);

                break;

            case StaticInstance staticMesh:
                // The window of a static mesh holds the OCB and the color, so an engine without an OCB for them needs the color picker alone.
                if (staticMesh.CanBeColored() && (!rules.HasStaticOcb || wantsColor))
                    colors.Pick(staticMesh);
                else if (rules.HasStaticOcb)
                    editing.Edit<StaticWindowViewModel>(staticMesh, owner);
                else
                    notifications.NotifyOrClear("Light mode for this static mesh was set to dynamic. Color can't be edited.", PopupType.Info);

                break;

            case FlybyCameraInstance flybyCamera:
                flybyCameras.Edit(flybyCamera, owner);
                break;

            case CameraInstance camera:
                editing.Edit<CameraWindowViewModel>(camera, owner);
                break;

            case SpriteInstance sprite:
                if (InteractiveChecks.IsSupported(notifications, rules.HasRoomSprites, "Room sprite"))
                    editing.Edit<SpriteWindowViewModel>(sprite, owner);

                break;

            case SinkInstance sink:
                editing.Edit<SinkWindowViewModel>(sink, owner);
                break;

            case SoundSourceInstance soundSource:
                editing.Edit<SoundSourceWindowViewModel>(soundSource, owner);
                break;

            case TriggerInstance trigger:
                triggers.Edit(trigger, owner);
                break;

            case ImportedGeometryInstance geometry when wantsColor:
                colors.Pick(geometry);
                break;

            case ImportedGeometryInstance geometry:
                editing.EditGeometry(geometry, session.Level.Settings, owner);
                break;

            case LightInstance:
                colors.PickOfSelectedLight();
                break;

            case VolumeInstance volume:
                if (InteractiveChecks.IsSupported(notifications, rules.HasVolumes, "Trigger volume"))
                    eventSets.Open(global: false, owner, volume);

                break;

            case MemoInstance memo:
                editing.Edit<MemoWindowViewModel>(memo, owner);
                break;

            case PortalInstance portal:
                if (InteractiveChecks.IsSupported(notifications, rules.HasPortalMirror, "Portal properties"))
                    editing.EditPortal(portal, owner);

                break;
        }
    }
}
