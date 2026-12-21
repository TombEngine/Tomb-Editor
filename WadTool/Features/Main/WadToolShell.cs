#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.IO;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.AgentBridge;
using WadTool.Documents;
using WadTool.Features.Dialogs;
using WadTool.History;
using WadTool.Notifications;
using WadTool.Operations;
using WadTool.Services;
using WadTool.Sessions;
using WadTool.Settings;

namespace WadTool.Features.Main;

/// <summary>The kinds of object that the commands of the main window create.</summary>
public enum WadObjectKind
{
    /// <summary>A moveable.</summary>
    Moveable,

    /// <summary>A static mesh.</summary>
    Static,

    /// <summary>A sprite sequence.</summary>
    SpriteSequence
}

/// <summary>
/// What the main window does for the user, apart from the window itself: the operations of its menus, buttons and trees, and the operations that the commands of an agent run
/// without a dialog. The menus, the keys and the commands all call these methods.
/// </summary>
/// <remarks>
/// <para>
/// The methods of the first group open dialogs (through <see cref="IWadToolDialogs"/>, also the pickers of the files, and the operations of <see cref="WadActions"/>, which keep the other dialogs of their own) and
/// report to the user through the notifications of the main window. The methods of the second group (the operations on object ids, <see cref="ConvertLighting"/> and the ones after it) show nothing: they change
/// the destination wad, tell its document state about it, return what they did and throw <see cref="InvalidOperationException"/> when they cannot.
/// </para>
/// <para>
/// <see cref="CanSave"/> and <see cref="CanSaveAs"/> keep the rules that the main window view model had before the shell took them over: the second becomes available with the
/// first change (or for a wad that has no file) and stays available while a destination exists. The shell follows the changes on the messenger and reads the state again when it is
/// asked, so the answer does not depend on which recipient of a change runs first.
/// </para>
/// </remarks>
public sealed class WadToolShell : IDisposable
{
    private readonly WadToolClass _tool;
    private readonly WadToolSettingsSession _settings;
    private readonly INotificationService _notifications;
    private readonly IWadToolDialogs _dialogs;
    private readonly IWadWorkspace _workspace;
    private readonly IWadDocument _document;
    private readonly IWadSelection _selection;
    private readonly IReferenceLevelService _referenceLevel;
    private readonly IMessenger _messenger;
    private readonly UserRunActivity _activity;
    private bool _saveAsLatched;

    /// <summary>Initializes a new instance of the <see cref="WadToolShell"/> class.</summary>
    /// <param name="tool">The tool object, which the interactive operations of <see cref="WadActions"/> take.</param>
    /// <param name="settings">The settings session: the configuration that the operations read and the list of the recent wads.</param>
    /// <param name="notifications">The notifications of the main window, which the interactive operations report to.</param>
    /// <param name="dialogs">The dialogs and windows that the interactive operations open.</param>
    /// <param name="workspace">
    /// The open wads and the main selection; every operation that changes the destination records its step in the undo history of its session and reports the change to its document state.
    /// </param>
    /// <param name="document">The open wads as the commands read them: the unsaved mark of the destination, which Save and Save As follow.</param>
    /// <param name="selection">The objects selected in the trees, which deleting and copying take.</param>
    /// <param name="referenceLevel">The reference level, which the shell loads and unloads.</param>
    /// <param name="messenger">The messenger of WadTool, whose changes of the destination the availability of Save As follows.</param>
    /// <param name="activity">Counts what the user is doing, which the agent bridge reads; the questions that the shell asks outside a command run are recorded in it.</param>
    public WadToolShell(
        WadToolClass tool,
        WadToolSettingsSession settings,
        INotificationService notifications,
        IWadToolDialogs dialogs,
        IWadWorkspace workspace,
        IWadDocument document,
        IWadSelection selection,
        IReferenceLevelService referenceLevel,
        IMessenger messenger,
        UserRunActivity activity)
    {
        _tool = tool;
        _settings = settings;
        _notifications = notifications;
        _dialogs = dialogs;
        _workspace = workspace;
        _document = document;
        _selection = selection;
        _referenceLevel = referenceLevel;
        _messenger = messenger;
        _activity = activity;

        _messenger.Register<WadToolShell, WadSessionChangedMessage>(this, static (shell, _) => shell.UpdateSaveAsLatch());
        _messenger.Register<WadToolShell, WadChangedMessage>(this, static (shell, _) => shell.UpdateSaveAsLatch());
        _messenger.Register<WadToolShell, UnsavedChangesMarkedMessage>(this, static (shell, _) => shell.UpdateSaveAsLatch());
        UpdateSaveAsLatch();
    }

    /// <summary>Gets a value indicating whether the destination has changes that can be saved, or no file yet.</summary>
    public bool CanSave
        => _document.DestinationWad is { } wad && (_document.HasUnsavedChanges || string.IsNullOrEmpty(wad.FileName));

    /// <summary>Gets a value indicating whether the destination can be saved under another file name.</summary>
    public bool CanSaveAs
    {
        get
        {
            UpdateSaveAsLatch();

            return _saveAsLatched;
        }
    }

    /// <summary>Stops following the messenger.</summary>
    public void Dispose()
        => _messenger.UnregisterAll(this);

    // Interactive operations.

    /// <summary>Asks what to do with unsaved changes before the destination is replaced or the program closes.</summary>
    /// <returns><see langword="false"/> when the user cancels; otherwise <see langword="true"/>, after a save if the user asked for one (its outcome does not block the follow-up).</returns>
    /// <remarks>The questions, and the save that the user asks for, are the user's work: the agent bridge refuses the runs of an agent while they are open.</remarks>
    public bool CanDiscardChanges()
    {
        using var userRun = _activity.BeginUserRun();

        if (!CanSave || _workspace.Destination?.Wad is not { WadIsEmpty: false } wad)
            return true;

        var choice = _dialogs.AskToSaveChanges();

        if (choice == MessageBoxOutcome.Cancel)
            return false;

        if (choice == MessageBoxOutcome.Yes)
            WadActions.SaveWad(_tool, _settings, _notifications, _dialogs.Owner, wad, false, _dialogs);

        return true;
    }

    /// <summary>Makes a new destination wad, after the user decided what happens to the unsaved changes of the old one.</summary>
    public void NewWad()
    {
        if (CanDiscardChanges())
            WadActions.CreateNewWad(_tool, _dialogs.Owner);
    }

    /// <summary>Opens a wad as the destination, after the user decided what happens to the unsaved changes of the old one.</summary>
    /// <param name="path">The wad to open, or <see langword="null"/> to ask the user with the file dialog.</param>
    public void OpenDestination(string? path = null)
    {
        if (!CanDiscardChanges())
            return;

        if (string.IsNullOrWhiteSpace(path))
            WadActions.LoadWadOpenFileDialog(_tool, _settings, _notifications, _dialogs.Owner, true, _dialogs);
        else
            WadActions.LoadWad(_tool, _settings, _notifications, _dialogs.Owner, true, path);
    }

    /// <summary>Opens a wad as the source.</summary>
    /// <param name="path">The wad to open, or <see langword="null"/> to ask the user with the file dialog.</param>
    public void OpenSource(string? path = null)
    {
        if (string.IsNullOrWhiteSpace(path))
            WadActions.LoadWadOpenFileDialog(_tool, _settings, _notifications, _dialogs.Owner, false, _dialogs);
        else
            WadActions.LoadWad(_tool, _settings, _notifications, _dialogs.Owner, false, path);
    }

    /// <summary>Saves the destination wad.</summary>
    /// <param name="saveAs"><see langword="true"/> to ask for the file even when the wad has one.</param>
    public void Save(bool saveAs)
        => WadActions.SaveWad(_tool, _settings, _notifications, _dialogs.Owner, _tool.DestinationWad, saveAs, _dialogs);

    /// <summary>Clears the list of the recent wads.</summary>
    public void ClearRecentFiles()
        => _settings.ClearRecentFiles();

    /// <summary>Closes the main window, which asks about unsaved changes.</summary>
    public void Exit()
        => _dialogs.RequestClose();

    /// <summary>Loads the reference level, which is remembered for the next start.</summary>
    /// <param name="path">The project to load, or <see langword="null"/> to ask the user with the file dialog.</param>
    public void LoadReference(string? path = null)
        => WadActions.LoadReferenceLevel(_referenceLevel, _dialogs.Owner, string.IsNullOrWhiteSpace(path) ? null : path);

    /// <summary>Unloads the reference level, so the next start loads none.</summary>
    public void UnloadReference()
        => _referenceLevel.Unload();

    /// <summary>Creates a new object in a slot that the user chooses, and selects it.</summary>
    /// <param name="kind">The kind of the object.</param>
    public void CreateObject(WadObjectKind kind)
    {
        IWadObject initial = kind switch
        {
            WadObjectKind.Moveable => new WadMoveable(new WadMoveableId()),
            WadObjectKind.Static => new WadStatic(new WadStaticId()),
            _ => new WadSpriteSequence(new WadSpriteSequenceId())
        };

        var result = RunRecordedAfterAsking(
            "StepCreateObject",
            begin => WadActions.CreateObject(_tool, _notifications, initial, _dialogs, begin));

        if (result is not null)
            _dialogs.SelectInDestinationTree([result]);
    }

    /// <summary>Opens the editor of the selected object: the animation, static or sprite sequence editor.</summary>
    /// <remarks>
    /// The history ends when the editor reports a change. The signal of each editor: the mesh editor tells the tool object only when it edited something (its own
    /// flag of unsaved changes, which every edit sets, including the hidden state, generated vertex data and the replacement of a texture, or a replaced mesh), and the properties dialog only
    /// when a value changed. The animation, static, sprite sequence and skeleton editors write their data
    /// into the object whenever the user accepts the window and have no flag of an edit that is reliable enough to skip that write, so an accepted window without an edit ends the history
    /// too: a barrier that was not needed costs a few steps, and a barrier that was missed would cost an object.
    /// </remarks>
    public void EditObject()
        => RunUnrecorded("BarrierEditObject", () => EditorLaunch.EditObject(_tool, _settings.Configuration, _referenceLevel, _notifications, _dialogs.Owner));

    /// <summary>Opens the skeleton editor for the selected moveable.</summary>
    public void EditSkeleton()
        => RunUnrecorded("BarrierEditSkeleton", () => EditorLaunch.EditSkeleton(_tool, _settings.Configuration, _dialogs.Owner));

    /// <summary>Opens the Lua properties of the destination wad.</summary>
    /// <param name="focusSelected"><see langword="true"/> to start on the selected object.</param>
    public void EditProperties(bool focusSelected)
    {
        var focus = focusSelected ? _workspace.Destination?.Wad.TryGet(_workspace.MainSelection?.Id)?.Id : null;

        RunUnrecorded("BarrierEditProperties", () => EditorLaunch.EditLuaProperties(_tool, _notifications, _dialogs.Owner, focus));
    }

    /// <summary>Opens the mesh editor on the selected object.</summary>
    public void ShowMeshEditor()
        => RunUnrecorded("BarrierEditMeshes", () => _dialogs.ShowMeshEditor(_workspace.MainSelection?.Id));

    /// <summary>Opens the mesh editor on the first object of the destination wad (the item of the Debug menu).</summary>
    public void ShowDebugMeshEditor()
    {
        using var userRun = _activity.BeginUserRun();

        RunUnrecorded("BarrierEditMeshes", () => _dialogs.ShowMeshEditor(null));
    }

    /// <summary>Opens the editor of the animated textures.</summary>
    /// <remarks>
    /// The editor changes the animated texture sets of the wad only, which no step holds, so it ends no history. The dialog raises the unsaved mark when it
    /// closes with another set of sets, and that mark stays whatever an undo does (<see cref="WadHistory"/>).
    /// </remarks>
    public void ShowAnimatedTextures()
        => _dialogs.ShowAnimatedTextures();

    /// <summary>Opens the dialog of the options, then applies the options that the tool object reads (the depth of the undo).</summary>
    public void ShowOptions()
    {
        _dialogs.ShowOptions();
        _tool.UndoManager.Resize(_settings.Configuration.AnimationEditor_UndoDepth);
    }

    /// <summary>Opens the About window.</summary>
    public void ShowAbout()
        => _dialogs.ShowAbout();

    /// <summary>Asks for a new slot for the selected object and moves it there.</summary>
    public void ChangeSlot()
    {
        var result = RunRecordedAfterAsking("StepChangeSlot", begin => WadActions.ChangeSlot(_tool, _notifications, _dialogs, begin));

        if (result is not null)
            _dialogs.SelectInDestinationTree([result]);
    }

    /// <summary>Deletes the objects that are selected in the destination tree, after the user confirms, and clears the main selection.</summary>
    /// <remarks>The key Delete and the button of the toolbar are this operation.</remarks>
    public void DeleteSelected()
    {
        var ids = _selection.GetSelectedObjects(WadArea.Destination);

        if (ids.Count == 0 || _workspace.Destination is null)
            return;

        if (!_dialogs.ConfirmDeleteObjects())
            return;

        RemoveObjects(ids);
    }

    /// <summary>Copies the objects that are selected in the source tree into the destination wad.</summary>
    /// <param name="otherSlot"><see langword="true"/> to ask for a slot for every object.</param>
    public void CopyFromSource(bool otherSlot)
    {
        var ids = _selection.GetSelectedObjects(WadArea.Source);
        var result = RunRecordedAfterAsking(
            "StepCopyObjects",
            begin => WadActions.CopyObject(_tool, _settings.Configuration, _notifications, [.. ids], otherSlot, _dialogs, begin));

        if (result is null)
        {
            _notifications.Notify("No objects were copied.", PopupType.Info);
        }
        else if (result.Count > 0)
        {
            _dialogs.SelectInDestinationTree(result);
        }
        else
        {
            _notifications.Notify("No objects were copied because they are already in different slots.", PopupType.Warning);
        }
    }

    /// <summary>Converts the destination wad to the newer engine format, saves it under a name that the user chooses and opens it.</summary>
    public void ConvertToTombEngine()
    {
        var owner = _dialogs.Owner;
        var converted = WadEngineConversion.ToTombEngine(_tool.DestinationWad, TombEngineConverter.ReferenceWadPath);

        if (WadActions.SaveWad(_tool, _settings, _notifications, owner, converted, true, _dialogs))
        {
            WadActions.LoadWad(_tool, _settings, _notifications, owner, true, converted.FileName);
            _notifications.Notify("Destination wad was converted and saved to " + converted.FileName + ".", PopupType.Info);
        }
    }

    // Operations without a dialog.

    /// <summary>Sets the lighting type of the meshes of objects of the destination wad.</summary>
    /// <param name="ids">The objects.</param>
    /// <param name="type">The lighting type.</param>
    /// <returns>The number of meshes that were changed; the wad is reported as changed when it is not zero.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open.</exception>
    /// <exception cref="ArgumentException">An id names no object of the wad; nothing has changed.</exception>
    public int ConvertLighting(IReadOnlyList<IWadObjectId> ids, WadMeshLightingType type)
    {
        var (wad, history, document) = RequireDestination();
        var objects = WadObjectOperations.RequireObjects(wad, ids);

        var meshes = WadObjectOperations.GatherObjectMeshes(wad, objects, out _);

        return history.RunRecorded(
            "StepConvertLighting",
            () => Changed(document, WadObjectOperations.ConvertLighting(wad, objects, type)),
            meshes,
            WadMeshParts.Lighting);
    }

    /// <summary>Changes the texture mapping mode of the meshes of objects of the destination wad.</summary>
    /// <param name="ids">The objects.</param>
    /// <param name="uvMapped"><see langword="true"/> for UV-mapped textures, <see langword="false"/> for tiled textures.</param>
    /// <returns>The number of meshes that were converted; the wad is reported as changed when it is not zero.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open.</exception>
    /// <exception cref="ArgumentException">An id names no object of the wad; nothing has changed.</exception>
    public int ConvertUvMapping(IReadOnlyList<IWadObjectId> ids, bool uvMapped)
    {
        var (wad, history, document) = RequireDestination();
        var objects = WadObjectOperations.RequireObjects(wad, ids);

        var meshes = WadObjectOperations.GatherObjectMeshes(wad, objects, out _);

        return history.RunRecorded(
            "StepConvertTextureMapping",
            () => Changed(document, WadObjectOperations.ConvertUvMapping(wad, objects, uvMapped)),
            meshes,
            WadMeshParts.Polygons);
    }

    /// <summary>Packs the textures of objects of the destination wad into shared texture pages.</summary>
    /// <param name="ids">The objects.</param>
    /// <returns>The number of objects that were packed, or zero when nothing could be packed; the wad is reported as changed when it is not zero.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open.</exception>
    /// <exception cref="ArgumentException">An id names no object of the wad; nothing has changed.</exception>
    public int ConsolidateTextures(IReadOnlyList<IWadObjectId> ids)
    {
        var (wad, history, document) = RequireDestination();
        var objects = WadObjectOperations.RequireObjects(wad, ids);

        var meshes = WadObjectOperations.GatherObjectMeshes(wad, objects, out _);

        return history.RunRecorded(
            "StepConsolidateTextures",
            () => WadObjectOperations.ConsolidateTextures(wad, objects, out int packed) ? Changed(document, packed) : 0,
            meshes,
            WadMeshParts.Polygons);
    }

    /// <summary>Removes objects from the destination wad; the main selection is cleared when it names one of them, and stays otherwise.</summary>
    /// <param name="ids">The objects.</param>
    /// <returns>The number of objects that were removed; the wad is reported as changed, and the selection is cleared when it names a removed object, only when it is not zero.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open.</exception>
    /// <exception cref="ArgumentException">An id names no object of the wad; nothing has been removed.</exception>
    public int RemoveObjects(IReadOnlyList<IWadObjectId> ids)
    {
        var (wad, history, document) = RequireDestination();
        var objects = WadObjectOperations.RequireObjects(wad, ids);

        if (objects.Count == 0)
            return 0;

        return history.RunRecorded("StepRemoveObjects", () =>
        {
            WadObjectOperations.RemoveObjects(wad, objects);

            // The selection goes only when it names one of the objects that left; another object, or the source tree, stays selected (what an agent removes does not move the user's selection).
            if (_workspace.MainSelection is { WadArea: WadArea.Destination } selection && objects.Contains(selection.Id))
                _workspace.MainSelection = null;

            document.NotifyChanged();

            return objects.Count;
        });
    }

    /// <summary>Moves an object of the destination wad to another slot.</summary>
    /// <param name="oldId">The slot of the object.</param>
    /// <param name="newId">The slot to move it to.</param>
    /// <exception cref="InvalidOperationException">No destination wad is open.</exception>
    /// <exception cref="ArgumentException">The object is not there, the new slot is of another kind or is occupied; nothing has changed.</exception>
    public void AssignId(IWadObjectId oldId, IWadObjectId newId)
    {
        var (wad, history, document) = RequireDestination();

        history.RunRecorded("StepChangeSlot", () =>
        {
            WadObjectOperations.AssignId(wad, oldId, newId);

            // The selected object moved with its slot: the selection follows it.
            if (_workspace.MainSelection is { WadArea: WadArea.Destination } selection && selection.Id.Equals(oldId))
                _workspace.MainSelection = new MainSelection { WadArea = WadArea.Destination, Id = newId };

            document.NotifyChanged();

            return 0;
        });
    }

    private (Wad2 Wad, WadHistory History, WadDocumentState Document) RequireDestination()
    {
        var destination = _workspace.Destination ?? throw new InvalidOperationException("No destination wad is open.");

        return (destination.Wad, WadHistory.Of(destination), WadDocumentState.Of(destination));
    }

    // An operation that asks first changes nothing while no destination is open (it tells the user and stops before the action that begins the change), so there is no history to record in.
    private T RunRecordedAfterAsking<T>(string step, Func<Action, T> operation)
        => _workspace.Destination is { } destination ? WadHistory.Of(destination).RunRecordedAfterAsking(step, operation) : operation(static () => { });

    // An editor or a dialog of the wad that runs while no destination is open has no history to end.
    private void RunUnrecorded(string barrier, Action operation)
    {
        if (_workspace.Destination is { } destination)
            WadHistory.Of(destination).RunUnrecorded(barrier, operation);
        else
            operation();
    }

    private static int Changed(WadDocumentState document, int count)
    {
        if (count > 0)
            document.NotifyChanged();

        return count;
    }

    // Save As becomes available with the first change (or for a new and imported wad) and stays available while a destination exists.
    private void UpdateSaveAsLatch()
    {
        if (_document.DestinationWad is not { } wad)
            _saveAsLatched = false;
        else if (string.IsNullOrEmpty(wad.FileName) || _document.HasUnsavedChanges)
            _saveAsLatched = true;
    }
}
