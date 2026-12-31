#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.MessageBox;
using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.LevelData;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Wpf.Extensions;
using WadTool.Documents;
using WadTool.Features.Dialogs.LuaProperties;
using WadTool.History;
using WadTool.Notifications;
using WadTool.Operations;
using WadTool.Selection;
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
/// What the main window does for the user, apart from the window itself: the operations of its menus, buttons and trees. The menus, the keys and the commands all call
/// these methods.
/// </summary>
/// <remarks>
/// <para>
/// The methods of the first group ask first (through the prompts of the main window, <see cref="IWadFilePrompts"/> and <see cref="IWadObjectPrompts"/>), then run the core of the
/// operation (<see cref="WadFileService"/>, <see cref="WadContentService"/>) with the answers, open windows (<see cref="IWadToolDialogs"/>, the editors through <see cref="IEditorLauncher"/>), and report to the user through the
/// notifications of the main window. The methods of the second group (the operations on object ids, <see cref="ConvertLighting"/> and the ones after it) show nothing: they change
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
    private const string NoDestinationObject = "No object of the destination wad is selected.";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly WadToolSettingsSession _settings;
    private readonly INotificationService _notifications;
    private readonly IWadToolDialogs _dialogs;
    private readonly IWadFilePrompts _filePrompts;
    private readonly IWadObjectPrompts _objectPrompts;
    private readonly WadFileService _files;
    private readonly WadContentService _content;
    private readonly TombEngineReferenceWad _referenceWad;
    private readonly IEditorLauncher _editors;
    private readonly IWadWorkspace _workspace;
    private readonly IReferenceLevelService _referenceLevel;
    private readonly IMessenger _messenger;
    private readonly MissingExtensionNotice? _missingExtensions;
    private bool _saveAsLatched;

    /// <summary>Initializes a new instance of the <see cref="WadToolShell"/> class.</summary>
    /// <param name="settings">The settings session: the configuration that the operations read and the list of the recent wads.</param>
    /// <param name="notifications">The notifications of the main window, which the interactive operations report to.</param>
    /// <param name="dialogs">The windows that the interactive operations open.</param>
    /// <param name="filePrompts">The questions of New, Open, Save and the reference level.</param>
    /// <param name="objectPrompts">The questions of the operations on objects: the slots, the deletion and the copy.</param>
    /// <param name="files">The core of New, Open and Save, which fills the roles of the open wads and saves the destination.</param>
    /// <param name="content">The core of the changes of objects, which records each change as one step of the history of the destination.</param>
    /// <param name="referenceWad">The reference wad of the newer engine, which the conversion of the destination reads.</param>
    /// <param name="editors">Opens the item editors, each in an editor session of its own.</param>
    /// <param name="workspace">
    /// The open wads, the main selection and the selection of the trees, which deleting and copying take; every operation that changes the destination records its step in the undo
    /// history of its session and reports the change to its document state, whose unsaved mark Save and Save As follow.
    /// </param>
    /// <param name="referenceLevel">The reference level, which the shell loads and unloads.</param>
    /// <param name="messenger">The messenger of WadTool, whose changes of the destination the availability of Save As follows.</param>
    /// <param name="missingExtensions">Words the warning about data of extensions that do not run, or <see langword="null"/> without extensions.</param>
    public WadToolShell(
        WadToolSettingsSession settings,
        INotificationService notifications,
        IWadToolDialogs dialogs,
        IWadFilePrompts filePrompts,
        IWadObjectPrompts objectPrompts,
        WadFileService files,
        WadContentService content,
        TombEngineReferenceWad referenceWad,
        IEditorLauncher editors,
        IWadWorkspace workspace,
        IReferenceLevelService referenceLevel,
        IMessenger messenger,
        MissingExtensionNotice? missingExtensions = null)
    {
        _settings = settings;
        _notifications = notifications;
        _dialogs = dialogs;
        _filePrompts = filePrompts;
        _objectPrompts = objectPrompts;
        _files = files;
        _content = content;
        _referenceWad = referenceWad;
        _editors = editors;
        _workspace = workspace;
        _referenceLevel = referenceLevel;
        _messenger = messenger;
        _missingExtensions = missingExtensions;

        _messenger.Register<WadToolShell, WadSessionChangedMessage>(this, static (shell, _) => shell.UpdateSaveAsLatch());
        _messenger.Register<WadToolShell, WadChangedMessage>(this, static (shell, _) => shell.UpdateSaveAsLatch());
        _messenger.Register<WadToolShell, UnsavedChangesMarkedMessage>(this, static (shell, _) => shell.UpdateSaveAsLatch());
        UpdateSaveAsLatch();
    }

    /// <summary>Gets a value indicating whether the destination has changes that can be saved, or no file yet.</summary>
    public bool CanSave
        => _workspace.Destination is { } destination && WadDocumentState.Of(destination).NeedsSave;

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
    /// <returns><see langword="false"/> when the user cancels, or asked for a save that did not happen (its file prompt was canceled or the write failed); otherwise <see langword="true"/>.</returns>
    public bool CanDiscardChanges()
    {
        if (!CanSave || _workspace.Destination?.Wad is not { WadIsEmpty: false } wad)
            return true;

        var choice = _filePrompts.AskToSaveChanges();

        if (choice == MessageBoxOutcome.Cancel)
            return false;

        return choice != MessageBoxOutcome.Yes || SaveWad(wad, ask: false).IsDone;
    }

    /// <summary>Makes a new destination wad, after the user decided what happens to the unsaved changes of the old one.</summary>
    /// <param name="version">The game version, or <see langword="null"/> to ask the user with the New window.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd NewWad(TRVersion.Game? version = null)
    {
        if (!CanDiscardChanges() || (version ?? _filePrompts.PickNewWadGameVersion()) is not { } gameVersion)
            return CommandEnd.Cancelled;

        _files.CreateNew(gameVersion);

        return CommandEnd.Done;
    }

    /// <summary>Opens a wad as the destination, after the user decided what happens to the unsaved changes of the old one.</summary>
    /// <param name="path">The wad to open, or <see langword="null"/> to ask the user with the file dialog.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd OpenDestination(string? path = null)
        => CanDiscardChanges() ? Open(WadArea.Destination, path) : CommandEnd.Cancelled;

    /// <summary>Opens a wad as the source.</summary>
    /// <param name="path">The wad to open, or <see langword="null"/> to ask the user with the file dialog.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd OpenSource(string? path = null)
        => Open(WadArea.Source, path);

    /// <summary>Loads a wad file into a role without asking about the wad it replaces: a load that fails or that the user cancels is told and changes nothing.</summary>
    /// <param name="area">The role.</param>
    /// <param name="path">The file: a wad2, a legacy wad or a level of the classic games.</param>
    /// <returns>How it ended.</returns>
    /// <remarks>A legacy wad asks for the files it misses while it loads; a wad2 of a newer version of WadTool loads with a warning that data was lost, and so does a wad2 that is damaged. A destination with data of extensions that do not run loads with a warning that names them; a source is never saved, so there is nothing to warn of.</remarks>
    public CommandEnd Load(WadArea area, string path)
    {
        Wad2 wad;

        try
        {
            wad = _files.Read(path, _filePrompts.LoadQuestions);

            string?[] warnings =
            [
                wad.HasUnknownData ? "Loaded wad2 is of newer version.\nSome data was lost. Don't save this wad2 and use newest version of Wad Tool."
                    : wad.HasDamagedData ? "Parts of this wad2 are damaged and could not be read.\nIf you save it over its file, they are lost for good. Save it under another name and keep the original file."
                    : null,
                area is WadArea.Destination ? _missingExtensions?.Describe(path, wad.ExtensionParts.Parts.Select(static part => (part.Id, part.Name))) : null
            ];

            // One popup takes the place of another.
            if (string.Join("\n\n", warnings.OfType<string>()) is { Length: > 0 } warning)
                _notifications.Notify(warning, PopupType.Warning);
        }
        catch (OperationCanceledException)
        {
            return CommandEnd.Cancelled;
        }
        catch (Exception exc)
        {
            s_logger.Info(exc, "Unable to load " + (area == WadArea.Destination ? "destination" : "source") + " file from '" + path + "'.");

            return Fail("Loading the file failed! \n" + exc.Message);
        }

        _files.Install(area, wad, path);

        return CommandEnd.Done;
    }

    // Opens a wad in a role, asking for the file when none is given.
    private CommandEnd Open(WadArea area, string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            path = _filePrompts.PickWadToOpen(_workspace.Get(area)?.Wad.FileName, area == WadArea.Destination);

        return path is null ? CommandEnd.Cancelled : Load(area, path);
    }

    /// <summary>Saves the destination wad.</summary>
    /// <param name="saveAs"><see langword="true"/> to ask for the file even when the wad has one.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd Save(bool saveAs)
        => SaveWad(_workspace.Destination?.Wad, saveAs);

    /// <summary>Saves the destination wad to a file without asking for one. A save that fails is not shown: the caller tells it.</summary>
    /// <param name="path">The file, which is replaced when it exists.</param>
    /// <returns>How it ended.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open.</exception>
    public CommandEnd SaveTo(string path)
        => Write(RequireDestination().Wad, path);

    /// <summary>Closes a wad, so none is open in its role. The user decides first what happens to unsaved changes of the destination.</summary>
    /// <param name="area">The role.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd Close(WadArea area)
    {
        if (area is WadArea.Destination && !CanDiscardChanges())
            return CommandEnd.Cancelled;

        _files.Replace(area, null);

        return CommandEnd.Done;
    }

    /// <summary>Clears the list of the recent wads.</summary>
    public void ClearRecentFiles()
        => _settings.ClearRecentFiles();

    /// <summary>Closes the main window, which asks about unsaved changes.</summary>
    /// <returns>How it ended.</returns>
    public CommandEnd Exit()
        => CommandEnd.FromWindow(_dialogs.RequestClose());

    /// <summary>Loads the reference level, which is remembered for the next start.</summary>
    /// <param name="path">The project to load, or <see langword="null"/> to ask the user with the file dialog.</param>
    /// <returns>How it ended; a file that cannot be read throws.</returns>
    public CommandEnd LoadReference(string? path = null)
    {
        if (string.IsNullOrWhiteSpace(path))
            path = _filePrompts.PickReferenceLevel();

        if (string.IsNullOrEmpty(path))
            return CommandEnd.Cancelled;

        _referenceLevel.Load(path);

        return CommandEnd.Done;
    }

    /// <summary>
    /// Loads the reference level of the last run again, when its file is still there. A file that cannot be read, for example a damaged one, is reported and stays remembered, so the program starts
    /// without it.
    /// </summary>
    public void LoadRememberedReference()
    {
        try
        {
            _referenceLevel.LoadRememberedProject();
        }
        catch (Exception exception)
        {
            string path = _settings.Configuration.Tool_ReferenceProject;

            s_logger.Warn(exception, "Unable to load the remembered reference project '" + path + "'.");
            _notifications.Notify("Loading the reference project '" + Path.GetFileName(path) + "' failed!\n" + exception.Message, PopupType.Error);
        }
    }

    /// <summary>Unloads the reference level, so the next start loads none.</summary>
    public void UnloadReference()
        => _referenceLevel.Unload();

    /// <summary>Creates a new object in a slot that the user chooses, and selects it.</summary>
    /// <param name="kind">The kind of the object.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd CreateObject(WadObjectKind kind)
    {
        if (_workspace.Destination?.Wad is not { } wad)
            return Refuse("You must have a destination wad opened.");

        IWadObjectId initial = kind switch
        {
            WadObjectKind.Moveable => new WadMoveableId(),
            WadObjectKind.Static => new WadStaticId(),
            _ => new WadSpriteSequenceId()
        };

        if (_objectPrompts.PickSlot(wad, initial, null, null) is not { } id)
            return CommandEnd.Cancelled;

        if (wad.Contains(id))
            return Refuse("The slot " + id.ToString(wad.GameVersion) + " is already occupied.");

        _content.CreateObject(id);
        _dialogs.SelectInDestinationTree([id]);

        return CommandEnd.Done;
    }

    /// <summary>Opens the editor of the selected object: the animation, static or sprite sequence editor.</summary>
    /// <remarks>
    /// The history ends when the editor reports a change. The signal of each editor: the mesh editor marks its wad only when it edited something (its own
    /// flag of unsaved changes, which every edit sets, including the hidden state, generated vertex data and the replacement of a texture, or a replaced mesh), and the properties dialog only
    /// when a value changed. The animation, static, sprite sequence and skeleton editors write their data
    /// into the object whenever the user accepts the window and have no flag of an edit that is reliable enough to skip that write, so an accepted window without an edit ends the history
    /// too: a barrier that was not needed costs a few steps, and a barrier that was missed would cost an object.
    /// </remarks>
    /// <returns>How it ended.</returns>
    public CommandEnd EditObject()
    {
        if (_workspace.MainSelection is not { WadArea: WadArea.Destination } selection || _workspace.Destination?.Wad.TryGet(selection.Id) is null)
            return CommandEnd.NotPossible(NoDestinationObject);

        return CommandEnd.FromWindow(RunUnrecorded("BarrierEditObject", _editors.EditObject));
    }

    /// <summary>Opens the skeleton editor for the selected moveable.</summary>
    /// <returns>How it ended.</returns>
    public CommandEnd EditSkeleton()
    {
        if (_workspace.MainSelection is not { WadArea: WadArea.Destination, Id: WadMoveableId } || _workspace.Destination is null)
            return CommandEnd.NotPossible(NoDestinationObject);

        return CommandEnd.FromWindow(RunUnrecorded("BarrierEditSkeleton", _editors.EditSkeleton));
    }

    /// <summary>Opens the Lua properties of the destination wad.</summary>
    /// <param name="focusSelected"><see langword="true"/> to start on the selected object.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd EditProperties(bool focusSelected)
    {
        var focus = focusSelected && _workspace.MainSelection?.Id is { } selectedId ? _workspace.Destination?.Wad.TryGet(selectedId)?.Id : null;

        if (_workspace.Destination is null)
            return Refuse("No destination wad is loaded.", PopupType.Info);

        return CommandEnd.FromWindow(RunUnrecorded("BarrierEditProperties", () => LuaPropertiesLaunch.EditLuaProperties(_workspace.Destination, _dialogs.Owner, focus)));
    }

    /// <summary>Opens the mesh editor on the selected object.</summary>
    public void ShowMeshEditor()
        => ShowMeshEditor(_workspace.MainSelection?.Id);

    /// <summary>Opens the mesh editor on the first object of the destination wad (the item of the Debug menu).</summary>
    public void ShowDebugMeshEditor()
        => ShowMeshEditor(null);

    private void ShowMeshEditor(IWadObjectId? focus)
    {
        RunUnrecorded("BarrierEditMeshes", () =>
        {
            _editors.ShowMeshEditor(focus);

            return true;
        });
    }

    /// <summary>Opens the editor of the animated textures.</summary>
    /// <remarks>
    /// The editor changes the animated texture sets of the wad only. The dialog records one step when it closes with other sets (<see cref="AnimatedTextureChanges"/>).
    /// </remarks>
    public void ShowAnimatedTextures()
        => _dialogs.ShowAnimatedTextures();

    /// <summary>Asks how and where to write the selected moveable to a 3D file, and writes it.</summary>
    /// <returns>How it ended.</returns>
    public CommandEnd ExportModel()
        => _dialogs.ExportModel();

    /// <summary>Asks for the factors of the selected moveable or static of the destination, and resizes it.</summary>
    /// <returns>How it ended.</returns>
    public CommandEnd ResizeModel()
        => _dialogs.ResizeModel();

    /// <summary>Opens the dialog of the options; an editor opened later reads the depth of its undo stack from them.</summary>
    /// <returns>How it ended.</returns>
    public CommandEnd ShowOptions()
        => CommandEnd.FromWindow(_dialogs.ShowOptions());

    /// <summary>Opens the About window.</summary>
    public void ShowAbout()
        => _dialogs.ShowAbout();

    /// <summary>Asks for a new slot for the selected object of the destination and moves it there; the selection moves with it.</summary>
    /// <returns>How it ended.</returns>
    public CommandEnd ChangeSlot()
    {
        if (_workspace.MainSelection is { WadArea: WadArea.Source })
            return CommandEnd.NotPossible(NoDestinationObject);

        var wad = _workspace.Destination?.Wad;

        if (_workspace.MainSelection?.Id is not { } selectedId || wad?.TryGet(selectedId) is not { } wadObject)
            return Refuse("You must have an object selected");

        var newId = _objectPrompts.PickSlot(wad, wadObject.Id, null, null);

        if (newId is null || newId.Equals(wadObject.Id))
            return CommandEnd.Cancelled;

        if (wad.Contains(newId))
            return Refuse("The slot " + newId.ToString(wad.GameVersion) + " is already occupied.");

        AssignId(wadObject.Id, newId);
        _dialogs.SelectInDestinationTree([newId]);

        return CommandEnd.Done;
    }

    /// <summary>Deletes the objects that are selected in the destination tree, after the user confirms, and clears the main selection.</summary>
    /// <remarks>The key Delete and the button of the toolbar are this operation.</remarks>
    /// <returns>How it ended.</returns>
    public CommandEnd DeleteSelected()
    {
        var ids = WadTreeSelection.ObjectsOf(_workspace, WadArea.Destination);

        if (ids.Count == 0 || _workspace.Destination is null)
            return CommandEnd.NotPossible(NoDestinationObject);

        if (!_objectPrompts.ConfirmDeleteObjects(ids.Count))
            return CommandEnd.Cancelled;

        RemoveObjects(ids);

        return CommandEnd.Done;
    }

    /// <summary>Copies the objects that are selected in the source tree into the destination wad.</summary>
    /// <param name="otherSlot"><see langword="true"/> to ask for a slot for every object.</param>
    /// <returns>How it ended.</returns>
    public CommandEnd CopyFromSource(bool otherSlot)
    {
        var result = CopyObjects(WadTreeSelection.ObjectsOf(_workspace, WadArea.Source), otherSlot, out var end);

        // The popup of the main window shows the last message, so the error that stopped the copy is the one that stays.
        if (end == CommandEnd.Cancelled)
            _notifications.Notify("No objects were copied.", PopupType.Info);

        if (result is null)
            return end;

        if (result.Count == 0)
            return Refuse("No objects were copied because they are already in different slots.", PopupType.Warning);

        _dialogs.SelectInDestinationTree(result);

        return CommandEnd.Done;
    }

    /// <summary>
    /// Copies objects of the source into the destination wad: asks every question of the copy first (the slots, an occupied slot, the character object of an older game), then copies
    /// as one step of the history of the destination and tells the user. A copy that the answers make impossible (a slot typed into the slot window that the object cannot take) is
    /// reported as an error and changes nothing.
    /// </summary>
    /// <param name="ids">The objects of the source.</param>
    /// <param name="otherSlot"><see langword="true"/> to ask for a slot for every object.</param>
    /// <returns>
    /// The slots that the objects were copied to, in their order, or <see langword="null"/> when nothing was copied (no wads, no objects, the user canceled, or the copy was not
    /// possible).
    /// </returns>
    public IReadOnlyList<IWadObjectId>? CopyObjects(IReadOnlyList<IWadObjectId> ids, bool otherSlot)
        => CopyObjects(ids, otherSlot, out _);

    // The copy of CopyObjects; end tells how it ended.
    private IReadOnlyList<IWadObjectId>? CopyObjects(IReadOnlyList<IWadObjectId> ids, bool otherSlot, out CommandEnd end)
    {
        if (_workspace.Destination?.Wad is not { } destination || _workspace.Source?.Wad is not { } source || ids.Count == 0)
        {
            end = Refuse("You must have two wads loaded and at least one source object selected.");
            return null;
        }

        if (CopyQuestions.AskSlots(source, destination, ids, otherSlot, _objectPrompts) is not { } requests)
        {
            end = CommandEnd.Cancelled;
            return null;
        }

        CopyPlan plan;

        try
        {
            // Every slot that is taken now is one that the user chose to replace.
            plan = _content.PlanCopy(WadArea.Source, requests, replace: true, useReferenceLara: false);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            s_logger.Warn(exception, "The copy of objects was not possible.");
            end = Fail("Nothing was copied. " + exception.Message);
            return null;
        }

        bool useReferenceLara = CopyQuestions.AskUseReferenceLara(plan, _objectPrompts);

        _content.RunCopy(WadArea.Source, plan, useReferenceLara);
        _notifications.Notify((ids.Count == 1 ? "Object" : "Objects") + " successfully copied.", PopupType.Info);

        end = CommandEnd.Done;

        return [.. plan.Items.Select(static item => item.To)];
    }

    /// <summary>Converts the destination wad to the newer engine format, saves it under a name that the user chooses and opens it, after the user decided what happens to the unsaved changes of the older one.</summary>
    /// <returns>How it ended.</returns>
    public CommandEnd ConvertToTombEngine()
    {
        var destination = _workspace.Destination?.Wad ?? throw new InvalidOperationException("No destination wad is open.");

        var losses = WadEngineConversion.FindLosses(destination);

        if (!losses.IsEmpty && !_objectPrompts.ConfirmConversionLosses(AskAboutLosses(destination, losses)))
            return CommandEnd.Cancelled;

        if (Convert() is not { } converted)
            return CommandEnd.Cancelled;

        // A wad without a file is read back as the destination when it is saved.
        var saved = SaveWad(converted, ask: true);

        if (saved.IsDone)
            _notifications.Notify("Destination wad was converted and saved to " + converted.FileName + ".", PopupType.Info);

        return saved;
    }

    /// <summary>
    /// Converts the destination wad to the newer engine format, saves it to a file and opens it, after the user decided what happens to the unsaved changes of the older one. What the conversion loses is not
    /// asked, and a save that fails is not shown: the caller tells both.
    /// </summary>
    /// <param name="path">The file, which is replaced when it exists, unless it is the one of the older wad.</param>
    /// <returns>How it ended.</returns>
    /// <exception cref="InvalidOperationException">No destination wad is open.</exception>
    public CommandEnd ConvertToTombEngine(string path)
    {
        _ = RequireDestination();

        if (Convert() is not { } converted)
            return CommandEnd.Cancelled;

        // The user can have saved the older wad to this file just now.
        return WadFileService.IsOwnFile(_workspace.Destination!.Wad, path) ? CommandEnd.NotPossible("The older wad has this file.") : Write(converted, path);
    }

    // Makes the converted wad, or null when the user keeps the older one. It takes the place of the older one, whose changes would be gone with it. A wad of an older format has no file to save to, which is no
    // change of the user.
    private Wad2? Convert()
        => WadDocumentState.Of(_workspace.Destination!).HasUnsavedChanges && !CanDiscardChanges() ? null : WadEngineConversion.ToTombEngine(_workspace.Destination!.Wad, _referenceWad.Path);

    // The question about what the converted wad does not hold any more.
    private static string AskAboutLosses(Wad2 wad, WadConversionLosses conversion)
    {
        const int maxNames = 10;

        var losses = new List<string>();

        void Add(string reason, IReadOnlyList<IWadObjectId> ids)
        {
            string[] names = [.. ids.Select(id => id.ToString(wad.GameVersion))];

            if (names.Length > 0)
                losses.Add(reason + ": " + string.Join(", ", names.Take(maxNames)) + (names.Length > maxNames ? " and " + (names.Length - maxNames) + " more" : string.Empty));
        }

        Add("No slot in Tomb Engine", conversion.WithoutSlot);
        Add("Another object takes the same slot", conversion.Overwritten);

        if (conversion.AnimatedTextures > 0)
            losses.Add("The animated texture sets (" + conversion.AnimatedTextures + ")");

        if (conversion.Notes)
            losses.Add("The notes of the wad");

        return "The converted wad will not hold:\n\n" + string.Join("\n", losses) + "\n\nDo you want to convert it anyway?";
    }

    // Saves a wad to its file with the wad2 extension, or to a file that the user chooses, through the file service. Tells the user what failed; the details are in the log.
    private CommandEnd SaveWad(Wad2? wad, bool ask)
    {
        if (wad is null)
            return Refuse("You have no wad opened. Nothing to save.", PopupType.Warning);

        string? outPath = string.IsNullOrWhiteSpace(wad.FileName) ? wad.FileName : Path.ChangeExtension(wad.FileName, "wad2");

        if (ask || string.IsNullOrWhiteSpace(outPath))
        {
            if (_filePrompts.PickWadToSave(outPath) is not { } pickedPath)
                return CommandEnd.Cancelled;

            outPath = pickedPath;
        }

        var end = Write(wad, outPath);

        if (end is { IsDone: false, Reason: { } reason } && end != CommandEnd.Cancelled)
            _filePrompts.ShowSaveError(outPath, reason);

        return end;
    }

    // Writes a wad to a file, after the question about a file that something else has changed.
    private CommandEnd Write(Wad2 wad, string path)
    {
        try
        {
            if (WadFileService.IsOwnFileChanged(wad, path) && !_filePrompts.ConfirmReplaceChangedFile(path))
                return CommandEnd.Cancelled;

            _files.Write(wad, path);
        }
        catch (Exception exc)
        {
            s_logger.Warn(exc, "Unable to save to '" + path + "'");

            return CommandEnd.Failed(exc.Message);
        }

        return CommandEnd.Done;
    }

    // Tells the user what is missing for the operation.
    private CommandEnd Refuse(string message, PopupType type = PopupType.Error)
    {
        _notifications.Notify(message, type);

        return CommandEnd.NotPossible(message);
    }

    // Tells the user what went wrong.
    private CommandEnd Fail(string message)
    {
        _notifications.Notify(message, PopupType.Error);

        return CommandEnd.Failed(message);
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

            // The selection goes only when it names one of the objects that left; another object, or the source tree, stays selected.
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

    // An editor or a dialog of the wad that runs while no destination is open has no history to end.
    private bool RunUnrecorded(string barrier, Func<bool> operation)
        => _workspace.Destination is { } destination ? WadHistory.Of(destination).RunUnrecorded(barrier, operation) : operation();

    private static int Changed(WadDocumentState document, int count)
    {
        if (count > 0)
            document.NotifyChanged();

        return count;
    }

    // Save As becomes available with the first change (or for a new and imported wad) and stays available while a destination exists.
    private void UpdateSaveAsLatch()
    {
        if (_workspace.Destination is not { } destination)
            _saveAsLatched = false;
        else if (WadDocumentState.Of(destination).NeedsSave)
            _saveAsLatched = true;
    }
}
