#nullable enable

using Keys = TombLib.Input.EditorKey;
using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Features.Dialogs.Camera;
using TombEditor.Features.Dialogs.EventSetEditor;
using TombEditor.Features.Dialogs.ImportedGeometryEditor;
using TombEditor.Features.Dialogs.Memo;
using TombEditor.Features.Dialogs.Moveable;
using TombEditor.Features.Dialogs.Portal;
using TombEditor.Features.Dialogs.Sink;
using TombEditor.Features.Dialogs.SoundSource;
using TombEditor.Features.Dialogs.Sprite;
using TombEditor.Features.Dialogs.Static;
using TombEditor.Features.Dialogs.Trigger;
using TombEditor.Lights;
using TombEditor.Objects;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Input;

namespace TombEditor.Features.Dialogs;

/// <summary>Opens the window, or the color picker, in which the user edits an object of the level.</summary>
internal static class ObjectWindows
{
    /// <summary>Lets the user edit the selected object.</summary>
    /// <param name="args">The arguments of the command.</param>
    public static void EditSelected(CommandArgs args)
    {
        if (args.Editor.SelectedObject is { } selected)
            Edit(args.Editor, selected, args.Window);
    }

    /// <summary>
    /// Lets the user edit an object. Ctrl opens the color picker of an object that has a window as well. An object that has neither is left alone, and one that the engine of the level does not have
    /// is refused with a message.
    /// </summary>
    /// <param name="editor">The editor.</param>
    /// <param name="instance">The object.</param>
    /// <param name="owner">The window that owns the dialogs.</param>
    public static void Edit(Editor editor, ObjectInstance instance, IWindowOwner? owner)
    {
        ObjectRules rules = editor.Level.Settings.Engine.Objects;
        bool wantsColor = KeyboardState.ModifierKeys.HasFlag(Keys.Control);

        switch (instance)
        {
            case MoveableInstance moveable:
                if (moveable.CanBeColored() && wantsColor)
                    editor.Service<ObjectColors>().Pick(moveable);
                else
                    ObjectWindowEditing.Edit(editor, moveable, new MoveableWindowViewModel(moveable), owner);

                break;

            case StaticInstance staticMesh:
                // The window of a static mesh holds the OCB and the color, so an engine without an OCB for them needs the color picker alone.
                if (staticMesh.CanBeColored() && (!rules.HasStaticOcb || wantsColor))
                    editor.Service<ObjectColors>().Pick(staticMesh);
                else if (rules.HasStaticOcb)
                    ObjectWindowEditing.Edit(editor, staticMesh, new StaticWindowViewModel(staticMesh), owner);
                else
                    editor.SendMessage("Light mode for this static mesh was set to dynamic. Color can't be edited.", PopupType.Info);

                break;

            case FlybyCameraInstance flybyCamera:
                FlybyCameraEditing.Edit(editor, flybyCamera, owner);
                break;

            case CameraInstance camera:
                ObjectWindowEditing.Edit(editor, camera, new CameraWindowViewModel(camera), owner);
                break;

            case SpriteInstance sprite:
                if (InteractiveChecks.IsSupported(editor, rules.HasRoomSprites, "Room sprite"))
                    ObjectWindowEditing.Edit(editor, sprite, new SpriteWindowViewModel(sprite), owner);

                break;

            case SinkInstance sink:
                ObjectWindowEditing.Edit(editor, sink, new SinkWindowViewModel(sink), owner);
                break;

            case SoundSourceInstance soundSource:
                ObjectWindowEditing.Edit(editor, soundSource, new SoundSourceWindowViewModel(soundSource), owner);
                break;

            case TriggerInstance trigger:
                ObjectWindowEditing.Edit(editor, trigger, TriggerDialog.CreateViewModel(editor, trigger), owner);
                break;

            case ImportedGeometryInstance geometry when wantsColor:
                editor.Service<ObjectColors>().Pick(geometry);
                break;

            case ImportedGeometryInstance geometry:
                var geometryViewModel = new ImportedGeometryWindowViewModel(geometry, editor.Level.Settings);

                ObjectWindowEditing.Edit(editor, geometry, geometryViewModel, owner, () => geometryViewModel.NewLevelSettings);
                break;

            // The color that is edited is the one of the selected light, whichever light was given.
            case LightInstance:
                if (editor.SelectedObject is LightInstance selected)
                    editor.Service<LightEdits>().PickColor(selected);

                break;

            case VolumeInstance volume:
                if (InteractiveChecks.IsSupported(editor, rules.HasVolumes, "Trigger volume"))
                    editor.Service<EventSetEditorTool>().Open(global: false, owner, volume);

                break;

            case MemoInstance memo:
                ObjectWindowEditing.Edit(editor, memo, new MemoWindowViewModel(memo), owner);
                break;

            case PortalInstance portal:
                if (InteractiveChecks.IsSupported(editor, rules.HasPortalMirror, "Portal properties"))
                    EditPortal(editor, portal, owner);

                break;
        }
    }

    // The window of a portal pushes its undo step itself.
    private static void EditPortal(Editor editor, PortalInstance portal, IWindowOwner? owner)
    {
        var viewModel = new PortalWindowViewModel(portal, editor.UndoManager);

        DialogHost.Show(viewModel, owner);

        if (viewModel.DialogResult == true)
            editor.ObjectChange(portal, ObjectChangeType.Change);
    }
}
