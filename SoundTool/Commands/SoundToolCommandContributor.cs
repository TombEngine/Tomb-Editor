#nullable enable

using Nickelony.Toolkit.Commands;
using Nickelony.Toolkit.KeyBindings;
using SoundTool.ViewModels;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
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
/// state and needs no user. <see cref="CommandKind.Query"/> only reads.
/// </para>
/// <para>
/// The keys of Undo and Redo (Ctrl+Z, Ctrl+Y and Ctrl+Shift+Z) are declared with the commands <c>edit.undo</c> and <c>edit.redo</c> by the undo
/// slice, as <see cref="KeyScope.Editor"/> commands, so a text box keeps them (see <see cref="SoundEditingFocus"/>).
/// </para>
/// </remarks>
public sealed class SoundToolCommandContributor : ICommandContributor, IKeyBindingContributor
{
    private static readonly string[] s_globalWithoutKey =
    [
        SoundToolCommandIds.FileClearRecent,
        SoundToolCommandIds.ReferenceLoad,
        SoundToolCommandIds.ReferenceUnload,
        SoundToolCommandIds.AppExit,
        SoundToolCommandIds.SoundAdd,
        SoundToolCommandIds.SoundIncludeAll,
        SoundToolCommandIds.SoundExcludeAll,
        SoundToolCommandIds.SfxBuildTr2,
        SoundToolCommandIds.SfxBuildTr3,
        SoundToolCommandIds.SfxUnpack,
        SoundToolCommandIds.ToolsOptions,
        SoundToolCommandIds.HelpAbout
    ];

    private static readonly string[] s_editorWithoutKey =
    [
        SoundToolCommandIds.SoundDelete,
        SoundToolCommandIds.SoundReset,
        SoundToolCommandIds.SoundPlay,
        SoundToolCommandIds.SoundStop,
        SoundToolCommandIds.SampleAdd,
        SoundToolCommandIds.SampleBrowse,
        SoundToolCommandIds.SampleDelete
    ];

    private readonly MainViewModel _viewModel;
    private readonly ILocalizationService _text;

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

    /// <inheritdoc />
    public IEnumerable<CommandDescriptor> CreateCommands(ICommandStateNotifier state)
    {
        // The availability checks are polled, so the surfaces read them again whenever the state they look at changes.
        _viewModel.PropertyChanged += (_, e) => NotifyState(state, e);

        return
        [
            .. CreateFileCommands(),
            .. CreateReferenceCommands(),
            .. CreateCatalogCommands(),
            .. CreateSoundCommands(),
            .. CreateSampleCommands(),
            .. CreateSfxCommands(),
            .. CreateApplicationCommands()
        ];
    }

    /// <inheritdoc />
    public IEnumerable<WorkbenchKeyBinding> CreateKeyBindings(PrimaryModifierProfile primary)
    {
        // The file, search and application commands work wherever the focus is, as the window-level bindings did.
        yield return WorkbenchKeyBinding.Create(SoundToolCommandIds.FileNew, KeyScope.Global, primary.Stroke(KeyCode.N));
        yield return WorkbenchKeyBinding.Create(SoundToolCommandIds.FileOpen, KeyScope.Global, primary.Stroke(KeyCode.O));
        yield return WorkbenchKeyBinding.Create(SoundToolCommandIds.FileSave, KeyScope.Global, primary.Stroke(KeyCode.S));
        yield return WorkbenchKeyBinding.Create(SoundToolCommandIds.FileSaveAs, KeyScope.Global, primary.Stroke(KeyCode.S, KeyModifiers.Shift));
        yield return WorkbenchKeyBinding.Create(SoundToolCommandIds.SoundFindNext, KeyScope.Global, primary.Stroke(KeyCode.F), new KeyStroke(KeyCode.F3, KeyModifiers.None));

        // Copy and Paste act on the sounds window-wide, but a text input keeps them for its text, so they are Editor commands over SoundEditingFocus.
        yield return WorkbenchKeyBinding.Create(SoundToolCommandIds.SoundCopy, KeyScope.Editor, primary.Stroke(KeyCode.C));
        yield return WorkbenchKeyBinding.Create(SoundToolCommandIds.SoundPaste, KeyScope.Editor, primary.Stroke(KeyCode.V));

        // The other commands have no default key, and are declared so the user can bind them in the override file. The ones that edit the sounds
        // are Editor commands, so a key such as Delete that the user gives them never takes the key of a text box.
        foreach (string id in s_globalWithoutKey)
            yield return WorkbenchKeyBinding.Create(id, KeyScope.Global);

        foreach (string id in s_editorWithoutKey)
            yield return WorkbenchKeyBinding.Create(id, KeyScope.Editor);
    }

    private static void NotifyState(ICommandStateNotifier state, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.HasSelection) or nameof(MainViewModel.CanSave) or nameof(MainViewModel.HasReferenceLevel))
            state.RaiseCommandStateChanged();
    }

    // New, Open, Save and Save As are Interactive: New and Open ask what to do with unsaved changes, Open and Save As use a file dialog, and Save of an untitled
    // catalog asks for a file name. Clear recent only edits the list of the settings, so it is an Action.
    // Open takes an optional path: the menu of the recent files and the second instance send one, and a run without it asks the user. Even with a path it may ask about
    // unsaved changes, so it stays Interactive and an agent does not reach it.
    private IEnumerable<CommandDescriptor> CreateFileCommands()
    {
        yield return Command(SoundToolCommandIds.FileNew, CommandKind.Interactive, "FileNew", "CategoryFile", _viewModel.New);

        yield return CommandDescriptor.Create<OpenCatalogArguments, CatalogSummary>(
                SoundToolCommandIds.FileOpen,
                CommandKind.Interactive,
                (arguments, _, _) =>
                {
                    _viewModel.Open(string.IsNullOrWhiteSpace(arguments.Path) ? null : arguments.Path);

                    return Task.FromResult(_viewModel.GetCatalogSummary());
                })
            .WithTitle(Text("FileOpen"))
            .WithCategory(Text("CategoryFile"));

        yield return Command(SoundToolCommandIds.FileSave, CommandKind.Interactive, "FileSave", "CategoryFile", _viewModel.Save, () => _viewModel.CanSave ? null : Text("NothingToSave"));
        yield return Command(SoundToolCommandIds.FileSaveAs, CommandKind.Interactive, "FileSaveAs", "CategoryFile", _viewModel.SaveAs);
        yield return Command(SoundToolCommandIds.FileClearRecent, CommandKind.Action, "FileClearRecent", "CategoryFile", _viewModel.ClearRecent);
    }

    // Loading a reference project asks for a file, so it is Interactive; unloading it needs no one.
    private IEnumerable<CommandDescriptor> CreateReferenceCommands()
    {
        yield return Command(SoundToolCommandIds.ReferenceLoad, CommandKind.Interactive, "ReferenceLoad", "CategoryReference", () => _viewModel.LoadReference());
        yield return Command(SoundToolCommandIds.ReferenceUnload, CommandKind.Action, "ReferenceUnload", "CategoryReference", _viewModel.UnloadReference, NeedsReference);
    }

    // The query for agents: it reads the catalog and changes nothing.
    private IEnumerable<CommandDescriptor> CreateCatalogCommands()
    {
        yield return CommandDescriptor.Create(
                SoundToolCommandIds.CatalogList,
                CommandKind.Query,
                (_, _) => Task.FromResult(_viewModel.GetCatalogSummary()))
            .WithTitle(Text("CatalogList"))
            .WithCategory(Text("CategoryCatalog"))
            .WithDescription(Text("CatalogListDescription"));
    }

    // Add sound prompts for the id, so it is Interactive; it is the wrapper of the same code that sound.create runs with the id given, which an agent may run. Selecting a
    // sound changes only the selection, and Find next is Interactive because it tells the user when there is nothing to search. Delete asks for a confirmation.
    // Copy and Paste use the clipboard of the user but ask nothing, Reset, Play, Stop and the two bulk changes need no user either, so they are Actions.
    private IEnumerable<CommandDescriptor> CreateSoundCommands()
    {
        yield return Command(SoundToolCommandIds.SoundAdd, CommandKind.Interactive, "SoundAdd", "CategorySound", _viewModel.AddSound);

        yield return CommandDescriptor.Create<SoundCreateArguments, SoundSummary>(
                SoundToolCommandIds.SoundCreate,
                CommandKind.Action,
                (arguments, _, _) => Task.FromResult(CreateSound(arguments)))
            .WithTitle(Text("SoundCreate"))
            .WithCategory(Text("CategorySound"))
            .WithDescription(Text("SoundCreateDescription"));

        yield return CommandDescriptor.Create<SoundSelectArguments, SoundSummary>(
                SoundToolCommandIds.SoundSelect,
                CommandKind.Action,
                (arguments, _, _) => Task.FromResult(SelectSound(arguments)))
            .WithTitle(Text("SoundSelect"))
            .WithCategory(Text("CategorySound"))
            .WithDescription(Text("SoundSelectDescription"));

        yield return Command(SoundToolCommandIds.SoundDelete, CommandKind.Interactive, "SoundDelete", "CategorySound", _viewModel.DeleteSounds, NeedsSelection);
        yield return Command(SoundToolCommandIds.SoundCopy, CommandKind.Action, "SoundCopy", "CategorySound", _viewModel.Copy, NeedsSelection);
        yield return Command(SoundToolCommandIds.SoundPaste, CommandKind.Action, "SoundPaste", "CategorySound", _viewModel.Paste, NeedsSelection);
        yield return Command(SoundToolCommandIds.SoundReset, CommandKind.Action, "SoundReset", "CategorySound", _viewModel.Reset, NeedsSelection);
        yield return Command(SoundToolCommandIds.SoundPlay, CommandKind.Action, "SoundPlay", "CategorySound", _viewModel.Play, NeedsPlayable);
        yield return Command(SoundToolCommandIds.SoundStop, CommandKind.Action, "SoundStop", "CategorySound", _viewModel.Stop, NeedsReference);
        yield return Command(SoundToolCommandIds.SoundFindNext, CommandKind.Interactive, "SoundFindNext", "CategorySound", _viewModel.FindNext);
        yield return Command(SoundToolCommandIds.SoundIncludeAll, CommandKind.Action, "SoundIncludeAll", "CategorySound", _viewModel.IncludeAll);
        yield return Command(SoundToolCommandIds.SoundExcludeAll, CommandKind.Action, "SoundExcludeAll", "CategorySound", _viewModel.ExcludeAll);
    }

    // Add and Browse ask for a name or for files, so they are Interactive; deleting the selected samples asks nothing.
    private IEnumerable<CommandDescriptor> CreateSampleCommands()
    {
        yield return Command(SoundToolCommandIds.SampleAdd, CommandKind.Interactive, "SampleAdd", "CategorySample", _viewModel.AddSample, NeedsSelection);
        yield return Command(SoundToolCommandIds.SampleBrowse, CommandKind.Interactive, "SampleBrowse", "CategorySample", _viewModel.BrowseSamples, NeedsSelection);
        yield return Command(SoundToolCommandIds.SampleDelete, CommandKind.Action, "SampleDelete", "CategorySample", _viewModel.DeleteSample, NeedsSelection);
    }

    // Building and unpacking ask for folders and files and show the result in a message, so all three are Interactive.
    private IEnumerable<CommandDescriptor> CreateSfxCommands()
    {
        yield return Command(SoundToolCommandIds.SfxBuildTr2, CommandKind.Interactive, "SfxBuildTr2", "CategorySfx", _viewModel.BuildTr2);
        yield return Command(SoundToolCommandIds.SfxBuildTr3, CommandKind.Interactive, "SfxBuildTr3", "CategorySfx", _viewModel.BuildTr3);
        yield return Command(SoundToolCommandIds.SfxUnpack, CommandKind.Interactive, "SfxUnpack", "CategorySfx", _viewModel.Unpack);
    }

    // Options and About are dialogs, and Exit closes the window, which asks about unsaved changes.
    private IEnumerable<CommandDescriptor> CreateApplicationCommands()
    {
        yield return Command(SoundToolCommandIds.ToolsOptions, CommandKind.Interactive, "ToolsOptions", "CategoryTools", _viewModel.ShowOptions);
        yield return Command(SoundToolCommandIds.HelpAbout, CommandKind.Interactive, "HelpAbout", "CategoryHelp", _viewModel.ShowAbout);
        yield return Command(SoundToolCommandIds.AppExit, CommandKind.Interactive, "AppExit", "CategoryApplication", _viewModel.Exit);
    }

    private SoundSummary CreateSound(SoundCreateArguments arguments)
    {
        try
        {
            return SoundSummary.From(_viewModel.CreateSound(arguments.Id, arguments.Name));
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or InvalidOperationException)
        {
            throw new CommandInvalidArgumentsException(exception.Message, exception);
        }
    }

    private SoundSummary SelectSound(SoundSelectArguments arguments)
    {
        try
        {
            _viewModel.SelectSound(arguments.Id);

            return SoundSummary.From(_viewModel.SelectedSound ?? throw new InvalidOperationException("No sound is selected."));
        }
        catch (InvalidOperationException exception)
        {
            throw new CommandInvalidArgumentsException(exception.Message, exception);
        }
    }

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

    private string? NeedsSelection()
        => _viewModel.HasSelection ? null : Text("NoSoundSelected");

    private string? NeedsReference()
        => _viewModel.HasReferenceLevel ? null : Text("NoReferenceProject");

    private string? NeedsPlayable()
        => NeedsReference() ?? NeedsSelection();

    private string Text(string key)
        => _text["~SoundTool.Commands." + key];
}
