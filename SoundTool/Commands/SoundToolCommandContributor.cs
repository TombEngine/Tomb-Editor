#nullable enable

using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using SoundTool.Sfx;
using SoundTool.ViewModels;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TombLib.LevelData;
using TombLib.Workbench.AgentBridge;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Keys;
using TombLib.WPF.Services.Abstract;

namespace SoundTool.Commands;

/// <summary>
/// Gives the commands of SoundTool to the command host of the workbench, with their default keys: the menus, the buttons, the keys and the
/// agents all run a command by its id, and every handler calls into <see cref="MainViewModel"/>.
/// </summary>
/// <remarks>
/// <para>
/// The kind of a command says what it needs. <see cref="CommandKind.Interactive"/> is a command that opens a dialog, a prompt or a confirmation, or
/// may (a save of an untitled catalog, New and Open with unsaved changes): the agent bridge refuses it. <see cref="CommandKind.Action"/> changes
/// state and needs no user, and its operation never shows a dialog or a message: a failure is the failed run. <see cref="CommandKind.Query"/> only reads.
/// </para>
/// <para>
/// Each command is declared in one place with everything the surfaces need: the descriptor, the scope of its key and its default keys (<see cref="Entry"/>).
/// <see cref="KeyScope.Global"/> works wherever the focus is. <see cref="KeyScope.Editor"/> is for the commands that edit the sounds: they work everywhere
/// except in a text input (see <see cref="SoundEditingFocus"/>), so a key that the user gives them never takes the key of a text box. A command with no
/// key scope (<see langword="null"/>) cannot run from a key, because it needs arguments. A command with no default key is declared too, so the user can
/// bind it in the override file.
/// </para>
/// <para>
/// The commands <c>edit.undo</c> and <c>edit.redo</c> and their keys (Ctrl+Z, Ctrl+Y and Ctrl+Shift+Z) are declared by <see cref="SoundToolUndoContributor"/>,
/// as <see cref="KeyScope.Editor"/> commands.
/// </para>
/// </remarks>
public sealed class SoundToolCommandContributor : ICommandContributor, IKeyBindingContributor
{
    private const string TextPrefix = "~SoundTool.Commands.";

    // A list of names in an answer that grows with the catalog or the project is cut here; the answer gives the full count beside it.
    private const int ListedNames = 50;

    private readonly MainViewModel _viewModel;
    private readonly ILocalizationService _text;
    private readonly List<WeakReference<ICommandStateNotifier>> _notifiers = [];

    private IReadOnlyList<Entry>? _entries;

    /// <summary>
    /// Initializes a new instance of the <see cref="SoundToolCommandContributor"/> class.
    /// </summary>
    /// <param name="viewModel">The view model whose operations the commands run.</param>
    /// <param name="text">The texts of the titles, categories and reasons.</param>
    public SoundToolCommandContributor(MainViewModel viewModel, ILocalizationService text)
    {
        _viewModel = viewModel;
        _text = text;
    }

    /// <inheritdoc />
    public string Contributor => "soundtool";

    private IReadOnlyList<Entry> Entries => _entries ??= [.. CreateEntries()];

    /// <inheritdoc />
    public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
    {
        Follow(state);

        return [.. Entries.Select(static entry => entry.Descriptor)];
    }

    /// <inheritdoc />
    public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
        => [.. Entries.Where(static entry => entry.Scope is not null).Select(entry => CreateKeyBinding(entry, primary))];

    // The availability checks are polled, so the surfaces read them again whenever the state they look at changes. The view model is followed once, however
    // many hosts ask, and the hosts are held weakly, so a host that was disposed and dropped is not kept alive by this singleton.
    private void Follow(ICommandStateNotifier state)
    {
        lock (_notifiers)
        {
            if (_notifiers.Count == 0)
                _viewModel.PropertyChanged += HandleViewModelPropertyChanged;

            _notifiers.Add(new WeakReference<ICommandStateNotifier>(state));
        }
    }

    private static WorkbenchKeyBinding CreateKeyBinding(Entry entry, PrimaryModifierProfile primary)
        => WorkbenchKeyBinding.Create(entry.Descriptor.Id, entry.Scope.GetValueOrDefault(), entry.Keys?.Invoke(primary) ?? []);

    private void HandleViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(MainViewModel.HasSelection) or nameof(MainViewModel.CanSave) or nameof(MainViewModel.HasReferenceLevel)))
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
        // New, Open, Save and Save As are Interactive: New and Open ask what to do with unsaved changes, Open and Save As use a file dialog, and Save of an
        // untitled catalog asks for a file name. Clear recent only edits the list of the settings, so it is an Action.
        // Open takes an optional path: the menu of the recent files and the second instance send one, and a run without it asks the user. Even with a path it
        // may ask about unsaved changes, so it stays Interactive and an agent does not reach it.
        yield return new(
            Command(SoundToolCommandIds.FileNew, CommandKind.Interactive, "FileNew", "CategoryFile", _viewModel.New),
            KeyScope.Global,
            static primary => [primary.Stroke(KeyCode.N)]);

        yield return new(
            CreateOpen(),
            KeyScope.Global,
            static primary => [primary.Stroke(KeyCode.O)]);

        yield return new(
            Command(
                SoundToolCommandIds.FileSave,
                CommandKind.Interactive,
                "FileSave",
                "CategoryFile",
                _viewModel.Save,
                () => _viewModel.CanSave ? null : Text("NothingToSave")),
            KeyScope.Global,
            static primary => [primary.Stroke(KeyCode.S)]);

        yield return new(
            Command(SoundToolCommandIds.FileSaveAs, CommandKind.Interactive, "FileSaveAs", "CategoryFile", _viewModel.SaveAs),
            KeyScope.Global,
            static primary => [primary.Stroke(KeyCode.S, KeyModifiers.Shift)]);

        yield return new(
            Command(SoundToolCommandIds.FileClearRecent, CommandKind.Action, "FileClearRecent", "CategoryFile", _viewModel.ClearRecent),
            KeyScope.Global);

        // The same files for agents: a full path instead of the file dialog, and an argument instead of the question about unsaved changes. They answer the catalog as catalog.list does.
        yield return new(
            AgentCommand<NewCatalogArguments, CatalogSummary>(
                SoundToolCommandIds.CatalogNew,
                "CatalogNew",
                arguments =>
                {
                    _viewModel.CreateNew(arguments.DiscardUnsavedChanges);

                    return _viewModel.GetCatalogSummary();
                },
                categoryKey: "CategoryFile"),
            null);

        yield return new(
            AgentCommand<OpenCatalogFileArguments, CatalogSummary>(
                SoundToolCommandIds.CatalogOpen,
                "CatalogOpen",
                arguments =>
                {
                    _viewModel.OpenFile(AgentFilePaths.RequireExistingFile(arguments.Path, "sound catalog"), arguments.DiscardUnsavedChanges);

                    return _viewModel.GetCatalogSummary();
                },
                categoryKey: "CategoryFile"),
            null);

        yield return new(CreateCatalogSave(), null);

        yield return new(
            AgentCommand<SaveCatalogAsArguments, CatalogSummary>(SoundToolCommandIds.CatalogSaveAs, "CatalogSaveAs", SaveCatalogAs, categoryKey: "CategoryFile"),
            null);

        // Loading a reference project asks for a file, so it is Interactive; unloading it needs no one.
        yield return new(
            Command(
                SoundToolCommandIds.ReferenceLoad, CommandKind.Interactive, "ReferenceLoad", "CategoryReference", () => _viewModel.LoadReference()),
            KeyScope.Global);

        yield return new(
            Command(
                SoundToolCommandIds.ReferenceUnload, CommandKind.Action, "ReferenceUnload", "CategoryReference", _viewModel.UnloadReference, NeedsReference),
            KeyScope.Global);

        yield return new(
            AgentCommand<OpenReferenceArguments, ReferenceResult>(SoundToolCommandIds.ReferenceOpen, "ReferenceOpen", OpenReference, categoryKey: "CategoryReference"),
            null);

        // Exit closes the window, which asks about unsaved changes.
        yield return new(
            Command(SoundToolCommandIds.AppExit, CommandKind.Interactive, "AppExit", "CategoryApplication", _viewModel.Exit),
            KeyScope.Global);

        // The query for agents: it reads the catalog and changes nothing. Like the other commands for agents below, which need arguments, it has no key
        // scope.
        yield return new(CreateCatalogList(), null);

        // Add sound prompts for the id, so it is Interactive; it is the wrapper of the same code that sound.create runs with the id given, which an agent may run.
        // Selecting a sound changes only the selection, and Find next is Interactive because it tells the user when there is nothing to search (it is the one
        // sound command that works in a text box). Delete asks for a confirmation. Copy and Paste use the clipboard of the user but ask nothing, Reset, Play, Stop
        // and the two bulk changes need no user either, so they are Actions.
        yield return new(
            Command(SoundToolCommandIds.SoundAdd, CommandKind.Interactive, "SoundAdd", "CategorySound", _viewModel.AddSound),
            KeyScope.Editor);

        yield return new(
            AgentCommand<SoundCreateArguments, SoundSummary>(
                SoundToolCommandIds.SoundCreate,
                "SoundCreate",
                arguments => SoundSummary.From(_viewModel.CreateSound(arguments.Id, arguments.Name, RequireSampleFiles(arguments.SampleFiles ?? [], allowNone: true)))),
            null);

        yield return new(
            AgentCommand<SoundSelectArguments, SoundSummary>(
                SoundToolCommandIds.SoundSelect,
                "SoundSelect",
                arguments =>
                {
                    _viewModel.SelectSound(arguments.Id);

                    return SoundSummary.From(_viewModel.SelectedSound ?? throw new InvalidOperationException("No sound is selected."));
                }),
            null);

        // The commands that read and change one sound or the sounds of the catalog by id, for agents: none of them asks the user, and each answers with the state
        // that it made. They leave the selection alone, except that sound.assignId keeps a selected sound selected under its new id and sound.remove moves the
        // selection to the first sound when it removes the selected one. sound.remove is the form of Delete that asks nothing, and sound.setSamples replaces Add,
        // Browse and Delete of the samples, which work on the selection or ask for files.
        yield return new(
            AgentCommand<SoundArguments, SoundDetails>(
                SoundToolCommandIds.SoundGet,
                "SoundGet",
                arguments => SoundDetails.From(_viewModel.FindSound(arguments.Id).ToState()),
                CommandKind.Query),
            null);

        yield return new(
            AgentCommand<SoundEditArguments, SoundDetails>(
                SoundToolCommandIds.SoundEdit,
                "SoundEdit",
                arguments => SoundDetails.From(_viewModel.ChangeSound(arguments.Id, arguments.ApplyTo).ToState())),
            null);

        yield return new(
            AgentCommand<SoundSamplesArguments, SoundDetails>(
                SoundToolCommandIds.SoundSetSamples,
                "SoundSetSamples",
                arguments => SoundDetails.From(_viewModel.SetSamples(arguments.Id, arguments.Samples).ToState())),
            null);

        yield return new(
            AgentCommand<SoundAssignIdArguments, SoundDetails>(
                SoundToolCommandIds.SoundAssignId,
                "SoundAssignId",
                arguments => SoundDetails.From(_viewModel.AssignId(arguments.From, arguments.To).ToState())),
            null);

        yield return new(
            AgentCommand<SoundRemoveArguments, CatalogSummary>(
                SoundToolCommandIds.SoundRemove,
                "SoundRemove",
                arguments =>
                {
                    _viewModel.RemoveSounds(arguments.Ids);

                    return _viewModel.GetCatalogSummary();
                }),
            null);

        yield return new(
            AgentCommand<SoundSetIncludedArguments, CatalogSummary>(
                SoundToolCommandIds.SoundSetIncluded,
                "SoundSetIncluded",
                arguments =>
                {
                    _viewModel.SetIncluded(arguments.Ids, arguments.Included);

                    return _viewModel.GetCatalogSummary();
                }),
            null);

        // Change ID asks the user for the new id of the selected sound, so it is Interactive; it is the wrapper of the same code that sound.assignId runs.
        yield return new(
            Command(
                SoundToolCommandIds.SoundChangeId, CommandKind.Interactive, "SoundChangeId", "CategorySound", _viewModel.ChangeId, NeedsSelection),
            KeyScope.Editor);

        yield return new(
            Command(
                SoundToolCommandIds.SoundDelete, CommandKind.Interactive, "SoundDelete", "CategorySound", _viewModel.DeleteSounds, NeedsSelection),
            KeyScope.Editor);

        yield return new(
            Command(SoundToolCommandIds.SoundCopy, CommandKind.Action, "SoundCopy", "CategorySound", _viewModel.Copy, NeedsSelection),
            KeyScope.Editor,
            static primary => [primary.Stroke(KeyCode.C)]);

        yield return new(
            Command(SoundToolCommandIds.SoundPaste, CommandKind.Action, "SoundPaste", "CategorySound", _viewModel.Paste, NeedsSelection),
            KeyScope.Editor,
            static primary => [primary.Stroke(KeyCode.V)]);

        yield return new(
            Command(SoundToolCommandIds.SoundReset, CommandKind.Action, "SoundReset", "CategorySound", _viewModel.Reset, NeedsSelection),
            KeyScope.Editor);

        yield return new(
            Command(SoundToolCommandIds.SoundPlay, CommandKind.Action, "SoundPlay", "CategorySound", _viewModel.Play, NeedsPlayable),
            KeyScope.Editor);

        yield return new(
            Command(SoundToolCommandIds.SoundStop, CommandKind.Action, "SoundStop", "CategorySound", _viewModel.Stop, NeedsReference),
            KeyScope.Editor);

        yield return new(
            Command(SoundToolCommandIds.SoundFindNext, CommandKind.Interactive, "SoundFindNext", "CategorySound", _viewModel.FindNext),
            KeyScope.Global,
            static primary => [primary.Stroke(KeyCode.F), new KeyStroke(KeyCode.F3, KeyModifiers.None)]);

        yield return new(
            Command(SoundToolCommandIds.SoundIncludeAll, CommandKind.Action, "SoundIncludeAll", "CategorySound", _viewModel.IncludeAll),
            KeyScope.Editor);

        yield return new(
            Command(SoundToolCommandIds.SoundExcludeAll, CommandKind.Action, "SoundExcludeAll", "CategorySound", _viewModel.ExcludeAll),
            KeyScope.Editor);

        // Add and Browse ask for a name or for files, so they are Interactive; deleting the selected samples asks nothing.
        yield return new(
            Command(SoundToolCommandIds.SampleAdd, CommandKind.Interactive, "SampleAdd", "CategorySample", _viewModel.AddSample, NeedsSelection),
            KeyScope.Editor);

        yield return new(
            Command(
                SoundToolCommandIds.SampleBrowse, CommandKind.Interactive, "SampleBrowse", "CategorySample", _viewModel.BrowseSamples, NeedsSelection),
            KeyScope.Editor);

        yield return new(
            Command(SoundToolCommandIds.SampleDelete, CommandKind.Action, "SampleDelete", "CategorySample", _viewModel.DeleteSample, NeedsSelection),
            KeyScope.Editor);

        // Browse for agents: the files as full paths, and the sound by its id instead of the selection.
        yield return new(
            AgentCommand<AddSampleFilesArguments, SampleFilesResult>(SoundToolCommandIds.SampleAddFiles, "SampleAddFiles", AddSampleFiles, categoryKey: "CategorySample"),
            null);

        // Building and unpacking ask for folders and files and show the result in a message, so all three are Interactive.
        yield return new(
            Command(SoundToolCommandIds.SfxBuildTr2, CommandKind.Interactive, "SfxBuildTr2", "CategorySfx", _viewModel.BuildTr2),
            KeyScope.Global);

        yield return new(
            Command(SoundToolCommandIds.SfxBuildTr3, CommandKind.Interactive, "SfxBuildTr3", "CategorySfx", _viewModel.BuildTr3),
            KeyScope.Global);

        yield return new(
            Command(SoundToolCommandIds.SfxUnpack, CommandKind.Interactive, "SfxUnpack", "CategorySfx", _viewModel.Unpack),
            KeyScope.Global);

        // The same work for agents, with the folders and the files as arguments and the result as the answer.
        yield return new(AgentCommand<BuildSfxArguments, SfxBuildResult>(SoundToolCommandIds.SfxBuild, "SfxBuild", BuildSfx, categoryKey: "CategorySfx"), null);
        yield return new(AgentCommand<ExtractSfxArguments, SfxExtractResult>(SoundToolCommandIds.SfxExtract, "SfxExtract", ExtractSfx, categoryKey: "CategorySfx"), null);

        // Options and About are dialogs.
        yield return new(
            Command(SoundToolCommandIds.ToolsOptions, CommandKind.Interactive, "ToolsOptions", "CategoryTools", _viewModel.ShowOptions),
            KeyScope.Global);

        yield return new(
            Command(SoundToolCommandIds.HelpAbout, CommandKind.Interactive, "HelpAbout", "CategoryHelp", _viewModel.ShowAbout),
            KeyScope.Global);
    }

    private CommandDescriptor CreateOpen()
        => CommandDescriptor.Create<OpenCatalogArguments, CatalogSummary>(
                SoundToolCommandIds.FileOpen,
                CommandKind.Interactive,
                (arguments, _, _) =>
                {
                    _viewModel.Open(string.IsNullOrWhiteSpace(arguments.Path) ? null : arguments.Path);

                    return Task.FromResult(_viewModel.GetCatalogSummary());
                })
            .WithTitle(Text("FileOpen"))
            .WithCategory(Text("CategoryFile"));

    private CommandDescriptor CreateCatalogSave()
        => CommandDescriptor.Create(
                SoundToolCommandIds.CatalogSave,
                CommandKind.Action,
                (_, _) => Task.FromResult(Guarded(() =>
                {
                    _viewModel.SaveFile();

                    return _viewModel.GetCatalogSummary();
                })))
            .WithTitle(Text("CatalogSave"))
            .WithCategory(Text("CategoryFile"))
            .WithDescription(Text("CatalogSaveDescription"));

    // The file of the catalog is the one place that a save may replace without being told.
    private CatalogSummary SaveCatalogAs(SaveCatalogAsArguments arguments)
    {
        string path = AgentFilePaths.RequireWritablePath(arguments.Path, "XML sound catalog", ".xml");

        if (!AgentFilePaths.AreSameFile(path, _viewModel.CurrentArchive))
            AgentFilePaths.RequireFreeOrOverwrite(path, arguments.Overwrite);

        _viewModel.SaveFileAs(path);

        return _viewModel.GetCatalogSummary();
    }

    private SampleFilesResult AddSampleFiles(AddSampleFilesArguments arguments)
    {
        var addition = _viewModel.AddSampleFiles(arguments.Id, RequireSampleFiles(arguments.Files ?? [], allowNone: false));

        return new SampleFilesResult(
            SoundDetails.From(_viewModel.FindSound(arguments.Id).ToState()),
            addition.Added,
            addition.Skipped,
            _viewModel.FindSamplesOutsideReference(arguments.Id));
    }

    // The files that Browse offers: .wav files that exist, by full path.
    private static string[] RequireSampleFiles(IReadOnlyList<string> files, bool allowNone)
    {
        if (files.Count == 0 && !allowNone)
            throw new CommandInvalidArgumentsException("Name at least one sample file.");

        return [.. files.Select(static file => AgentFilePaths.RequireExistingFile(file, "sample file", ".wav"))];
    }

    private ReferenceResult OpenReference(OpenReferenceArguments arguments)
    {
        string path = AgentFilePaths.RequireExistingFile(arguments.Path, "Tomb Editor project", ".prj2");

        IReadOnlyList<string> folders = _viewModel.OpenReference(path);

        return new ReferenceResult(path, folders.Count, [.. folders.Take(ListedNames)]);
    }

    private SfxBuildResult BuildSfx(BuildSfxArguments arguments)
    {
        string name = arguments.GameVersion?.Trim() ?? string.Empty;

        if (!Enum.TryParse(name, ignoreCase: true, out TRVersion.Game version) || !MainSfxFile.Versions.Contains(version))
            throw new ArgumentException("The game version of a MAIN.SFX file is " + string.Join(" or ", MainSfxFile.Versions) + ", not \"" + name + "\".");

        string folder = AgentFilePaths.RequireExistingFolder(arguments.SampleFolder, "sample folder");
        string path = AgentFilePaths.RequireWritablePath(arguments.Path, "MAIN.SFX file", ".sfx");

        AgentFilePaths.RequireFreeOrOverwrite(path, arguments.Overwrite);

        var result = _viewModel.WriteSfx(version, folder, path);

        return new SfxBuildResult(path, version.ToString(), result.Sounds, result.Samples, result.MissingSamples.Count, [.. result.MissingSamples.Take(ListedNames)]);
    }

    private SfxExtractResult ExtractSfx(ExtractSfxArguments arguments)
    {
        string path = AgentFilePaths.RequireExistingFile(arguments.Path, "MAIN.SFX file", ".sfx");
        string folder = AgentFilePaths.RequireExistingFolder(arguments.Folder, "sample folder");

        if (!arguments.Overwrite)
        {
            string[] existing = [.. _viewModel.GetSfxTargets(folder).Where(File.Exists).Select(Path.GetFileName).OfType<string>()];

            if (existing.Length > 0)
                throw new CommandInvalidArgumentsException("The folder has sample files of the catalog already (" + string.Join(", ", existing) + "). Give overwrite to replace them.");
        }

        var result = _viewModel.ExtractSfx(path, folder);

        return new SfxExtractResult(folder, result.Sounds, result.Samples);
    }

    private CommandDescriptor CreateCatalogList()
        => CommandDescriptor.Create(
                SoundToolCommandIds.CatalogList,
                CommandKind.Query,
                (_, _) => Task.FromResult(_viewModel.GetCatalogSummary()))
            .WithTitle(Text("CatalogList"))
            .WithCategory(Text("CategoryCatalog"))
            .WithDescription(Text("CatalogListDescription"));

    // A command for agents, in the category of the sounds unless it names another: it takes an arguments record, asks nobody and answers with data. An argument that the view model
    // refuses (an id that names no sound or is taken, a value out of its range) is a run with invalid arguments, which tells the agent what to fix; the view model changes nothing then.
    private CommandDescriptor AgentCommand<TArguments, TResult>(
        string id,
        string titleKey,
        Func<TArguments, TResult> run,
        CommandKind kind = CommandKind.Action,
        string categoryKey = "CategorySound")
    {
        return CommandDescriptor.Create<TArguments, TResult>(
                id,
                kind,
                (arguments, _, _) => Task.FromResult(RunWithArguments(arguments, run)))
            .WithTitle(Text(titleKey))
            .WithCategory(Text(categoryKey))
            .WithDescription(Text(titleKey + "Description"));
    }

    private static TResult RunWithArguments<TArguments, TResult>(TArguments arguments, Func<TArguments, TResult> run)
        => Guarded(() => run(arguments));

    private static TResult Guarded<TResult>(Func<TResult> run)
    {
        try
        {
            return run();
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            throw new CommandInvalidArgumentsException(exception.Message, exception);
        }
    }

    private CommandDescriptor Command(
        string id,
        CommandKind kind,
        string titleKey,
        string categoryKey,
        Action run,
        Func<string?>? getUnavailableReason = null)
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

        // The commands that an agent can run say what they do; the Interactive ones need no description, because only the user runs them.
        if (_text.TryGet(TextPrefix + titleKey + "Description", out string? description))
            descriptor = descriptor.WithDescription(description);

        return getUnavailableReason is null ? descriptor : descriptor.WithAvailability(getUnavailableReason);
    }

    private string? NeedsSelection()
        => _viewModel.HasSelection ? null : Text("NoSoundSelected");

    private string? NeedsReference()
        => _viewModel.HasReferenceLevel ? null : Text("NoReferenceProject");

    private string? NeedsPlayable()
        => NeedsReference() ?? NeedsSelection();

    private string Text(string key)
        => _text[TextPrefix + key];

    // One command with everything that the surfaces need to know about it.
    private sealed record Entry(CommandDescriptor Descriptor, KeyScope? Scope, Func<PrimaryModifierProfile, KeyStroke[]>? Keys = null);
}
