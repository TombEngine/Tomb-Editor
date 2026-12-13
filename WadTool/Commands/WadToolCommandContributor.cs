#nullable enable

using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TombLib.Wad;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.WPF.Services.Abstract;
using WadTool.Features.Main;
using WadTool.Services;

namespace WadTool.Commands;

/// <summary>
/// Gives the commands of WadTool to the command host of the workbench: the menus, the buttons, the keys and the agents all run a command by its id, and every handler
/// calls into <see cref="WadToolShell"/>.
/// </summary>
/// <remarks>
/// <para>
/// The kind of a command says what it needs. <see cref="CommandKind.Interactive"/> is a command that opens a dialog, a prompt or a confirmation, or may (a save of an
/// untitled wad, New and Open with unsaved changes): the agent bridge refuses it. <see cref="CommandKind.Action"/> changes state and needs no user, and its operation never
/// shows a dialog or a message: a failure is the failed run. <see cref="CommandKind.Query"/> only reads. An Action that works on objects takes their ids as an argument; a run
/// without the argument, which is what a menu does, takes the objects that are selected in the destination tree.
/// </para>
/// <para>
/// Each command is declared in one place with everything the surfaces need: the descriptor, the scope of its key and its default keys (<see cref="Entry"/>).
/// <see cref="KeyScope.Global"/> works wherever the focus is. <see cref="KeyScope.Editor"/> is for the commands that work on the objects of the trees. A command with no key
/// scope (<see langword="null"/>) cannot run from a key, because it needs arguments. A command with no default key is declared too, so the user can bind it in the override
/// file.
/// </para>
/// </remarks>
public sealed class WadToolCommandContributor : ICommandContributor, IKeyBindingContributor
{
    private readonly WadToolShell _shell;
    private readonly IWadDocument _document;
    private readonly IWadSelection _selection;
    private readonly ILocalizationService _text;
    private readonly List<WeakReference<ICommandStateNotifier>> _notifiers = [];

    private IReadOnlyList<Entry>? _entries;

    /// <summary>Initializes a new instance of the <see cref="WadToolCommandContributor"/> class.</summary>
    /// <param name="shell">The operations that the commands run.</param>
    /// <param name="document">The open wads, which the availability of the commands reads.</param>
    /// <param name="selection">The selection of the trees, which the commands without ids and the availability read.</param>
    /// <param name="text">The texts of the titles, categories and reasons.</param>
    public WadToolCommandContributor(WadToolShell shell, IWadDocument document, IWadSelection selection, ILocalizationService text)
    {
        _shell = shell;
        _document = document;
        _selection = selection;
        _text = text;
    }

    /// <inheritdoc />
    public string Contributor => "wadtool";

    private IReadOnlyList<Entry> Entries => _entries ??= [.. CreateEntries()];

    /// <inheritdoc />
    public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
    {
        Follow(state);

        return [.. Entries.Select(static entry => entry.Descriptor)];
    }

    /// <inheritdoc />
    public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
        => [.. Entries.Where(static entry => entry.Scope is not null).Select(entry => WorkbenchKeyBinding.Create(entry.Descriptor.Id, entry.Scope.GetValueOrDefault(), entry.Keys?.Invoke(primary) ?? []))];

    // The availability checks are polled, so the surfaces read them again whenever the state they look at changes. The tool object is followed once, however many hosts ask,
    // and the hosts are held weakly, so a host that was disposed and dropped is not kept alive by this singleton. One notice for any change is enough at this size.
    private void Follow(ICommandStateNotifier state)
    {
        lock (_notifiers)
        {
            if (_notifiers.Count == 0)
                _document.EditorEventRaised += HandleEditorEvent;

            _notifiers.Add(new WeakReference<ICommandStateNotifier>(state));
        }
    }

    private void HandleEditorEvent(IEditorEvent editorEvent)
    {
        if (editorEvent is not (IWadChangedEvent or WadToolClass.ReferenceLevelChangedEvent or WadToolClass.UnsavedChangesEvent or WadToolClass.SelectedObjectsChangedEvent))
            return;

        ICommandStateNotifier[] alive;

        lock (_notifiers)
        {
            _notifiers.RemoveAll(static reference => !reference.TryGetTarget(out _));
            alive = [.. _notifiers.Select(static reference => reference.TryGetTarget(out var target) ? target : null).OfType<ICommandStateNotifier>()];
        }

        foreach (ICommandStateNotifier notifier in alive)
            notifier.RaiseCommandStateChanged();
    }

    private IEnumerable<Entry> CreateEntries()
    {
        // File. New and Open ask what to do with unsaved changes, Open and Save As use a file dialog, and Save of an untitled wad asks for a file name, so they are Interactive.
        // Open takes an optional path: an agent or the menu of the recent files may give one, and even then the user may be asked about unsaved changes.
        // Clear recent only edits the list of the settings, so it is an Action.
        // The six keys of the window are the keys that it always had: Open is the source wad, as it was.
        yield return new(
            Interactive(WadToolCommandIds.FileNew, "FileNew", "CategoryFile", _shell.NewWad),
            KeyScope.Global,
            static primary => [primary.Stroke(KeyCode.N)]);

        yield return new(
            CreateOpen(WadToolCommandIds.FileOpenDestination, "FileOpenDestination", _shell.OpenDestination),
            KeyScope.Global,
            static primary => [primary.Stroke(KeyCode.O, KeyModifiers.Shift)]);

        yield return new(
            CreateOpen(WadToolCommandIds.FileOpenSource, "FileOpenSource", _shell.OpenSource),
            KeyScope.Global,
            static primary => [primary.Stroke(KeyCode.O)]);

        yield return new(
            Interactive(WadToolCommandIds.FileSave, "FileSave", "CategoryFile", () => _shell.Save(saveAs: false), () => _shell.CanSave ? null : Text("NothingToSave")),
            KeyScope.Global,
            static primary => [primary.Stroke(KeyCode.S)]);

        yield return new(
            Interactive(WadToolCommandIds.FileSaveAs, "FileSaveAs", "CategoryFile", () => _shell.Save(saveAs: true), () => _shell.CanSaveAs ? null : Text("NoDestinationWad")),
            KeyScope.Global,
            static primary => [primary.Stroke(KeyCode.S, KeyModifiers.Shift)]);

        yield return new(
            Command(WadToolCommandIds.FileClearRecent, CommandKind.Action, "FileClearRecent", "CategoryFile", _shell.ClearRecentFiles).WithDescription(Text("FileClearRecentDescription")),
            KeyScope.Global);

        // Exit closes the window, which asks about unsaved changes.
        yield return new(Interactive(WadToolCommandIds.FileExit, "FileExit", "CategoryFile", _shell.Exit), KeyScope.Global);

        // The reference level. Loading asks for a file (with a path it asks nothing, but the command stays Interactive for every run); unloading needs no one.
        yield return new(CreateLoadReference(), KeyScope.Global, static primary => [primary.Stroke(KeyCode.O, KeyModifiers.Alt)]);

        yield return new(
            Command(
                    WadToolCommandIds.ReferenceUnload,
                    CommandKind.Action,
                    "ReferenceUnload",
                    "CategoryReference",
                    _shell.UnloadReference,
                    () => _document.ReferenceLevel is not null ? null : Text("NoReferenceLevel"))
                .WithDescription(Text("ReferenceUnloadDescription")),
            KeyScope.Global);

        // Creating an object asks for its slot. New objects, editors, slots, deletion and copies work on the objects of the trees, so they are Editor commands.
        yield return new(
            Interactive(WadToolCommandIds.ObjectNewMoveable, "ObjectNewMoveable", "CategoryObject", () => _shell.CreateObject(WadObjectKind.Moveable)),
            KeyScope.Editor);

        yield return new(
            Interactive(WadToolCommandIds.ObjectNewStatic, "ObjectNewStatic", "CategoryObject", () => _shell.CreateObject(WadObjectKind.Static)),
            KeyScope.Editor);

        yield return new(
            Interactive(WadToolCommandIds.ObjectNewSpriteSequence, "ObjectNewSpriteSequence", "CategoryObject", () => _shell.CreateObject(WadObjectKind.SpriteSequence)),
            KeyScope.Editor);

        yield return new(Interactive(WadToolCommandIds.ObjectEdit, "ObjectEdit", "CategoryObject", _shell.EditObject), KeyScope.Editor);

        yield return new(
            Interactive(WadToolCommandIds.ObjectEditSkeleton, "ObjectEditSkeleton", "CategoryObject", _shell.EditSkeleton, NeedsMoveable),
            KeyScope.Editor);

        yield return new(
            Interactive(WadToolCommandIds.ObjectEditProperties, "ObjectEditProperties", "CategoryObject", () => _shell.EditProperties(focusSelected: true), NeedsDestination),
            KeyScope.Editor);

        yield return new(Interactive(WadToolCommandIds.ObjectChangeSlot, "ObjectChangeSlot", "CategoryObject", _shell.ChangeSlot), KeyScope.Editor);

        // The key Delete and the button are this command: it asks for a confirmation, removes the selected objects and clears the selected object. The key works in the
        // destination tree only (see WadTreeFocus).
        yield return new(
            Interactive(WadToolCommandIds.ObjectDelete, "ObjectDelete", "CategoryObject", _shell.DeleteSelected, NeedsDestinationSelection),
            KeyScope.Editor,
            static _ => [new KeyStroke(KeyCode.Delete, KeyModifiers.None)]);

        yield return new(
            Interactive(WadToolCommandIds.ObjectCopyFromSource, "ObjectCopyFromSource", "CategoryObject", () => _shell.CopyFromSource(otherSlot: false), NeedsSourceSelection),
            KeyScope.Editor);

        yield return new(
            Interactive(WadToolCommandIds.ObjectCopyFromSourceToSlot, "ObjectCopyFromSourceToSlot", "CategoryObject", () => _shell.CopyFromSource(otherSlot: true), NeedsSourceSelection),
            KeyScope.Editor);

        // The Actions with ids, which an agent may run: the core of Delete and of Change slot, and the conversions of the Selection menu. They require their ids, so no key can
        // run them; the menus run them with the objects that are selected in the destination tree as the argument (see WadToolSelectionCommand).
        yield return new(CreateRemove(), null);
        yield return new(CreateAssignId(), null);
        yield return new(CreateConversion(WadToolCommandIds.LightingToVertexColors, "LightingToVertexColors", ids => _shell.ConvertLighting(ids, WadMeshLightingType.VertexColors)), null);
        yield return new(CreateConversion(WadToolCommandIds.LightingToNormals, "LightingToNormals", ids => _shell.ConvertLighting(ids, WadMeshLightingType.Normals)), null);
        yield return new(CreateConversion(WadToolCommandIds.UvToTiled, "UvToTiled", ids => _shell.ConvertUvMapping(ids, uvMapped: false)), null);
        yield return new(CreateConversion(WadToolCommandIds.UvToUvMapped, "UvToUvMapped", ids => _shell.ConvertUvMapping(ids, uvMapped: true)), null);
        yield return new(CreateConversion(WadToolCommandIds.TexturesConsolidate, "TexturesConsolidate", _shell.ConsolidateTextures), null);

        // The reads for agents: they change nothing and have no key.
        yield return new(CreateWadInfo(), null);
        yield return new(CreateObjectsList(), null);

        // Tools and help are dialogs. Converting saves a file that the user names, and opens it.
        yield return new(
            Interactive(WadToolCommandIds.ToolsAnimatedTextures, "ToolsAnimatedTextures", "CategoryTools", _shell.ShowAnimatedTextures, NeedsDestination),
            KeyScope.Global);

        yield return new(Interactive(WadToolCommandIds.ToolsMeshEditor, "ToolsMeshEditor", "CategoryTools", _shell.ShowMeshEditor, NeedsDestination), KeyScope.Global);

        yield return new(
            Interactive(WadToolCommandIds.ToolsItemProperties, "ToolsItemProperties", "CategoryTools", () => _shell.EditProperties(focusSelected: false), NeedsDestination),
            KeyScope.Global);

        yield return new(
            Interactive(WadToolCommandIds.ToolsConvertToTombEngine, "ToolsConvertToTombEngine", "CategoryTools", _shell.ConvertToTombEngine, NeedsDestination),
            KeyScope.Global);

        yield return new(Interactive(WadToolCommandIds.ToolsOptions, "ToolsOptions", "CategoryTools", _shell.ShowOptions), KeyScope.Global);
        yield return new(Interactive(WadToolCommandIds.HelpAbout, "HelpAbout", "CategoryHelp", _shell.ShowAbout), KeyScope.Global);
    }

    private CommandDescriptor CreateOpen(string id, string titleKey, Action<string?> open)
    {
        return CommandDescriptor.Create<OpenWadArguments, WadSummary>(
                id,
                CommandKind.Interactive,
                (arguments, _, _) =>
                {
                    open(string.IsNullOrWhiteSpace(arguments.Path) ? null : arguments.Path);

                    return Task.FromResult(CreateSummary(id == WadToolCommandIds.FileOpenSource ? WadArea.Source : WadArea.Destination));
                })
            .WithTitle(Text(titleKey))
            .WithCategory(Text("CategoryFile"));
    }

    private CommandDescriptor CreateLoadReference()
    {
        return CommandDescriptor.Create<LoadReferenceArguments, ReferenceLevelSummary>(
                WadToolCommandIds.ReferenceLoad,
                CommandKind.Interactive,
                (arguments, _, _) =>
                {
                    _shell.LoadReference(string.IsNullOrWhiteSpace(arguments.Path) ? null : arguments.Path);

                    return Task.FromResult(new ReferenceLevelSummary(_document.ReferenceLevel is not null, _document.ReferenceLevel?.Settings.LevelFilePath));
                })
            .WithTitle(Text("ReferenceLoad"))
            .WithCategory(Text("CategoryReference"));
    }

    private CommandDescriptor CreateRemove()
    {
        return CommandDescriptor.Create<RemoveObjectsArguments, ConversionResult>(
                WadToolCommandIds.ObjectRemove,
                CommandKind.Action,
                (arguments, _, _) => Task.FromResult(Guarded(() => new ConversionResult(_shell.RemoveObjects(RequireIds(arguments.Ids))))))
            .WithTitle(Text("ObjectRemove"))
            .WithCategory(Text("CategoryObject"))
            .WithDescription(Text("ObjectRemoveDescription"));
    }

    private CommandDescriptor CreateAssignId()
    {
        return CommandDescriptor.Create<AssignIdArguments, WadObjectSummary>(
                WadToolCommandIds.ObjectAssignId,
                CommandKind.Action,
                (arguments, _, _) => Task.FromResult(Guarded(() => AssignId(arguments))))
            .WithTitle(Text("ObjectAssignId"))
            .WithCategory(Text("CategoryObject"))
            .WithDescription(Text("ObjectAssignIdDescription"));
    }

    private WadObjectSummary AssignId(AssignIdArguments arguments)
    {
        var newId = ToId(arguments.To);

        _shell.AssignId(ToId(arguments.From), newId);

        return new WadObjectSummary(arguments.To, _document.DestinationWad is { } wad ? newId.ToString(wad.GameVersion) : string.Empty);
    }

    // A conversion needs the ids: the menus run it with the objects that are selected, and an agent names them. The availability is the one that the menus read.
    private CommandDescriptor CreateConversion(string id, string titleKey, Func<IReadOnlyList<IWadObjectId>, int> convert)
    {
        return CommandDescriptor.Create<ObjectIdsArguments, ConversionResult>(
                id,
                CommandKind.Action,
                (arguments, _, _) => Task.FromResult(Guarded(() => new ConversionResult(convert(RequireIds(arguments.Ids))))))
            .WithTitle(Text(titleKey))
            .WithCategory(Text("CategorySelection"))
            .WithDescription(Text(titleKey + "Description"))
            .WithAvailability(NeedsDestinationSelection);
    }

    private CommandDescriptor CreateWadInfo()
    {
        return CommandDescriptor.Create<WadAreaArguments, WadSummary>(
                WadToolCommandIds.WadInfo,
                CommandKind.Query,
                (arguments, _, _) => Task.FromResult(Guarded(() => CreateSummary(ParseArea(arguments.Area)))))
            .WithTitle(Text("WadInfo"))
            .WithCategory(Text("CategoryWad"))
            .WithDescription(Text("WadInfoDescription"));
    }

    private CommandDescriptor CreateObjectsList()
    {
        return CommandDescriptor.Create<WadAreaArguments, WadObjectList>(
                WadToolCommandIds.ObjectsList,
                CommandKind.Query,
                (arguments, _, _) => Task.FromResult(Guarded(() => CreateObjectList(ParseArea(arguments.Area)))))
            .WithTitle(Text("ObjectsList"))
            .WithCategory(Text("CategoryWad"))
            .WithDescription(Text("ObjectsListDescription"));
    }

    private WadSummary CreateSummary(WadArea area)
    {
        string name = area == WadArea.Source ? "source" : "destination";
        var wad = area == WadArea.Source ? _document.SourceWad : _document.DestinationWad;

        if (wad is null)
            return new WadSummary(name, false, null, null, false, 0, 0, 0);

        bool unsaved = area == WadArea.Destination && _document.HasUnsavedChanges;

        return new WadSummary(name, true, wad.FileName, wad.GameVersion.ToString(), unsaved, wad.Moveables.Count, wad.Statics.Count, wad.SpriteSequences.Count);
    }

    private WadObjectList CreateObjectList(WadArea area)
    {
        var wad = area == WadArea.Source ? _document.SourceWad : _document.DestinationWad;
        string name = area == WadArea.Source ? "source" : "destination";

        if (wad is null)
            return new WadObjectList(name, []);

        IEnumerable<IWadObjectId> ids =
        [
            .. wad.Moveables.Keys.Cast<IWadObjectId>(),
            .. wad.Statics.Keys.Cast<IWadObjectId>(),
            .. wad.SpriteSequences.Keys.Cast<IWadObjectId>()
        ];

        return new WadObjectList(name, [.. ids.Select(id => new WadObjectSummary(WadObjectIdArgument.From(id), id.ToString(wad.GameVersion)))]);
    }

    // An argument that cannot be used is the failure of the caller, which the host reports as invalid arguments; a state that does not allow the command is a failed run.
    private static T Guarded<T>(Func<T> run)
    {
        try
        {
            return run();
        }
        catch (ArgumentException exception)
        {
            throw new CommandInvalidArgumentsException(exception.Message, exception);
        }
    }

    // The ids of an Action are required: a run without them (or with null) is refused, and never takes what the user has selected.
    private static IReadOnlyList<IWadObjectId> RequireIds(IReadOnlyList<WadObjectIdArgument>? ids)
    {
        if (ids is null)
            throw new ArgumentException("The ids of the objects are required.");

        return [.. ids.Select(static id => id.ToId())];
    }

    private static IWadObjectId ToId(WadObjectIdArgument id)
        => id.ToId();

    private static WadArea ParseArea(string? area)
    {
        if (string.IsNullOrWhiteSpace(area) || area.Equals("destination", StringComparison.OrdinalIgnoreCase))
            return WadArea.Destination;

        if (area.Equals("source", StringComparison.OrdinalIgnoreCase))
            return WadArea.Source;

        throw new ArgumentException("The area is destination or source, not \"" + area + "\".");
    }

    private CommandDescriptor Interactive(string id, string titleKey, string categoryKey, Action run, Func<string?>? getUnavailableReason = null)
        => Command(id, CommandKind.Interactive, titleKey, categoryKey, run, getUnavailableReason);

    private CommandDescriptor Command(string id, CommandKind kind, string titleKey, string categoryKey, Action run, Func<string?>? getUnavailableReason = null)
    {
        var descriptor = CommandDescriptor.CreateWithoutResult(
                id,
                kind,
                (_, _) =>
                {
                    run();

                    return Task.CompletedTask;
                })
            .WithTitle(Text(titleKey))
            .WithCategory(Text(categoryKey));

        return getUnavailableReason is null ? descriptor : descriptor.WithAvailability(getUnavailableReason);
    }

    private string? NeedsDestination()
        => _document.DestinationWad is not null ? null : Text("NoDestinationWad");

    private string? NeedsMoveable()
        => _selection.MainSelection?.Id is WadMoveableId ? null : Text("NoMoveableSelected");

    private string? NeedsDestinationSelection()
        => _document.DestinationWad is not null && _selection.GetSelectedObjects(WadArea.Destination).Count > 0 ? null : Text("NoDestinationSelection");

    private string? NeedsSourceSelection()
        => _document.DestinationWad is not null && _document.SourceWad is not null && _selection.GetSelectedObjects(WadArea.Source).Count > 0 ? null : Text("NoSourceSelection");

    private string Text(string key)
        => _text["~WadToolCommands." + key];

    // One command with everything that the surfaces need to know about it.
    private sealed record Entry(CommandDescriptor Descriptor, KeyScope? Scope, Func<PrimaryModifierProfile, KeyStroke[]>? Keys = null);
}
