using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Toolkit.MessageBox;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Workbench.Commands;
using TombLib.Workbench.Dialogs;
using TombLib.WPF.Services.Abstract;
using WadTool.Features.Main;
using WadTool.Services;
using WadTool.Sessions;

namespace WadTool.Tests;

/// <summary>
/// The dialogs and the prompts of the main window with the answers a test sets, and a count of the requests. A strict instance fails on every request, which is how a test
/// proves that a command of the kind Action or Query never opens a dialog. A wad that loads asks nothing of it.
/// </summary>
internal sealed class TestWadToolDialogs : IWadToolDialogs, IWadFilePrompts, IWadObjectPrompts
{
    public bool Strict { get; set; }

    public int Calls { get; private set; }

    public MessageBoxOutcome SaveAnswer { get; set; } = MessageBoxOutcome.No;

    public string? OpenPath { get; set; }

    public string? SavePath { get; set; }

    public bool DeleteAnswer { get; set; } = true;

    public bool LaraAnswer { get; set; }

    public bool ReplaceChangedFileAnswer { get; set; }

    public bool ConversionAnswer { get; set; } = true;

    /// <summary>Gets or sets the answer to the dialog of a new wad; <see langword="null"/> cancels it.</summary>
    public TRVersion.Game? NewWadAnswer { get; set; }

    public string? ReferenceLevelPath { get; set; }

    /// <summary>Gets or sets a value indicating whether the user accepts the windows that change something by themselves.</summary>
    public bool WindowAnswer { get; set; } = true;

    /// <summary>Gets or sets what the fake does when it is asked, before it answers: a test reads the state of the program at the moment of the question.</summary>
    public Action<string>? OnAsked { get; set; }

    /// <summary>Gets the answers to the slot dialog, in order; a <see langword="null"/> entry is a canceled dialog, and an empty queue cancels too.</summary>
    public Queue<IWadObjectId?> SlotAnswers { get; } = new();

    /// <summary>Gets the slots that each request of the slot dialog hid, in order.</summary>
    public List<IReadOnlyList<uint>> HiddenSlots { get; } = [];

    /// <summary>Gets the answers to the question about an occupied slot, in order; an empty queue cancels.</summary>
    public Queue<MessageBoxOutcome> ReplaceAnswers { get; } = new();

    public List<string> Requests { get; } = [];

    /// <summary>Gets the texts that the user was told about a slot of a copy, or about what a conversion loses, in order.</summary>
    public List<string> Told { get; } = [];

    public List<IReadOnlyList<IWadObjectId>> Selected { get; } = [];

    /// <summary>Gets the number of objects that each question about a deletion named, in order.</summary>
    public List<int> DeletedCounts { get; } = [];

    public IWindowOwner Owner { get; } = new NoOwner();

    public IDialogHandler LoadQuestions { get; } = new ProgressReporterSimple();

    public MessageBoxOutcome AskToSaveChanges()
    {
        Count(nameof(AskToSaveChanges));

        return SaveAnswer;
    }

    public bool ConfirmDeleteObjects(int count)
    {
        DeletedCounts.Add(count);
        Count(nameof(ConfirmDeleteObjects));

        return DeleteAnswer;
    }

    public string? PickWadToOpen(string? previousPath, bool destination)
    {
        Count(nameof(PickWadToOpen));

        return OpenPath;
    }

    public string? PickWadToSave(string? currentPath)
    {
        Count(nameof(PickWadToSave));

        return SavePath;
    }

    public bool ConfirmReplaceChangedFile(string path)
    {
        Count(nameof(ConfirmReplaceChangedFile));
        Told.Add(path);

        return ReplaceChangedFileAnswer;
    }

    public void ShowSaveError(string path, string reason)
    {
        Count(nameof(ShowSaveError));
        Told.Add(path + ": " + reason);
    }

    public TRVersion.Game? PickNewWadGameVersion()
    {
        Count(nameof(PickNewWadGameVersion));

        return NewWadAnswer;
    }

    public string? PickReferenceLevel()
    {
        Count(nameof(PickReferenceLevel));

        return ReferenceLevelPath;
    }

    public IWadObjectId? PickSlot(Wad2 wad, IWadObjectId currentId, List<uint>? alreadyChosen, IEnumerable<uint>? allowedIds)
    {
        Count(nameof(PickSlot));
        HiddenSlots.Add([.. alreadyChosen ?? []]);

        return SlotAnswers.Count == 0 ? null : SlotAnswers.Dequeue();
    }

    public MessageBoxOutcome AskReplaceOccupiedSlot(string question)
    {
        Count(nameof(AskReplaceOccupiedSlot));

        return ReplaceAnswers.Count == 0 ? MessageBoxOutcome.Cancel : ReplaceAnswers.Dequeue();
    }

    public bool ConfirmConversionLosses(string question)
    {
        Count(nameof(ConfirmConversionLosses));
        Told.Add(question);

        return ConversionAnswer;
    }

    public void TellSlotUnavailable(string message)
    {
        Count(nameof(TellSlotUnavailable));
        Told.Add(message);
    }

    public bool AskReplaceIncompatibleLara()
    {
        Count(nameof(AskReplaceIncompatibleLara));

        return LaraAnswer;
    }

    public void WarnReferenceWadMissing()
        => Count(nameof(WarnReferenceWadMissing));

    /// <summary>Gets or sets whether the user lets the main window close.</summary>
    public bool ClosesOnRequest { get; set; } = true;

    public void SelectInDestinationTree(IReadOnlyList<IWadObjectId> ids)
    {
        Count(nameof(SelectInDestinationTree));
        Selected.Add(ids);
    }

    public bool RequestClose()
    {
        Count(nameof(RequestClose));

        return ClosesOnRequest;
    }

    public bool ShowOptions()
    {
        Count(nameof(ShowOptions));

        return WindowAnswer;
    }

    public void ShowAbout()
        => Count(nameof(ShowAbout));

    public void ShowAnimatedTextures()
        => Count(nameof(ShowAnimatedTextures));

    public CommandEnd ExportModel()
    {
        Count(nameof(ExportModel));

        return CommandEnd.FromWindow(WindowAnswer);
    }

    public CommandEnd ResizeModel()
    {
        Count(nameof(ResizeModel));

        return CommandEnd.FromWindow(WindowAnswer);
    }

    private void Count(string request)
    {
        Calls++;
        Requests.Add(request);
        OnAsked?.Invoke(request);

        if (Strict)
            throw new InvalidOperationException("A dialog was asked for: " + request);
    }

    private sealed class NoOwner : IWindowOwner
    {
        public nint Handle => 0;
    }
}

/// <summary>
/// The launcher of the item editors with what a test plays while an editor is open, and a count of the requests. A strict instance fails on every request, which is how a test
/// proves that a command of the kind Action or Query never opens an editor.
/// </summary>
internal sealed class TestEditorLauncher : IEditorLauncher
{
    public bool Strict { get; set; }

    /// <summary>Gets or sets a value indicating whether the user accepts the editors.</summary>
    public bool Accepts { get; set; } = true;

    /// <summary>Gets or sets what the mesh editor does while it is open, so a test can play an editor that changed the wad.</summary>
    public Action? OnShowMeshEditor { get; set; }

    /// <summary>Gets or sets what the mesh editor of a parent editor answers for the mesh that it gets; without it the user cancels.</summary>
    public Func<WadMesh, WadMesh?>? OnEditMesh { get; set; }

    /// <summary>Gets or sets the mesh that the user chooses from the wad; without it the user cancels.</summary>
    public WadMesh? ChosenMesh { get; set; }

    public List<string> Requests { get; } = [];

    public bool EditObject()
    {
        Count(nameof(EditObject));

        return Accepts;
    }

    public bool EditSkeleton()
    {
        Count(nameof(EditSkeleton));

        return Accepts;
    }

    public void ShowMeshEditor(IWadObjectId? focusObjectId)
    {
        Count(nameof(ShowMeshEditor));
        OnShowMeshEditor?.Invoke();
    }

    public WadMesh? EditMesh(EditorSession parent, WadMesh mesh, IWindowOwner owner)
    {
        Count(nameof(EditMesh));

        return OnEditMesh?.Invoke(mesh);
    }

    public WadMesh? ChooseMesh(EditorSession parent, IWindowOwner owner)
    {
        Count(nameof(ChooseMesh));

        return ChosenMesh;
    }

    private void Count(string request)
    {
        Requests.Add(request);

        if (Strict)
            throw new InvalidOperationException("An editor was asked for: " + request);
    }
}

/// <summary>Makes the preview panel of the main window without the rendering device, so a test can build the window on a machine with no graphics.</summary>
internal sealed class TestPreviewPanelFactory : IPreviewPanelFactory
{
    public WadTool.Controls.PanelRenderingMainPreview Create(Configuration configuration)
        => new() { Configuration = configuration };
}

/// <summary>
/// The message boxes of the program with a count of the calls, for both services that show them (the one of the program and the one of the workbench).
/// A strict instance fails on every call.
/// </summary>
internal sealed class TestMessages : IMessageService, IMessageBoxService
{
    public bool Strict { get; set; }

    public int Calls { get; private set; }

    public List<string> Errors { get; } = [];

    public List<string> Informations { get; } = [];

    public void ShowInformation(string message, string caption = "Information")
    {
        Count();
        Informations.Add(message);
    }

    public void ShowError(string message, string caption = "Error")
    {
        Count();
        Errors.Add(message);
    }

    public bool ShowConfirmation(string message, string caption = "Are you sure?", bool? defaultValue = null, bool isRisky = false)
    {
        Count();

        return true;
    }

    public T ShowConfirmation<T>(string message, string caption, T yesValue, T noValue, T? cancelValue = null, T? defaultValue = null, bool isRisky = false)
        where T : struct
    {
        Count();

        return yesValue;
    }

    public Task<MessageBoxOutcome> ShowAsync(
        string message,
        string? caption = null,
        MessageBoxButtons buttons = MessageBoxButtons.OK,
        MessageBoxIcon icon = MessageBoxIcon.None,
        MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.None,
        CancellationToken cancellationToken = default)
    {
        if (icon == MessageBoxIcon.Error)
            ShowError(message, caption ?? string.Empty);
        else
            ShowInformation(message, caption ?? string.Empty);

        return Task.FromResult(MessageBoxOutcome.OK);
    }

    public Task<TOutcome> ShowAsync<TOutcome>(string message, string? caption, MessageBoxIcon icon, IReadOnlyList<MessageBoxButton<TOutcome>> buttons, CancellationToken cancellationToken = default)
        where TOutcome : struct
        => throw new InvalidOperationException("A box with buttons of its own was asked for.");

    public Task<MessageBoxPromptResult> PromptAsync(
        string message,
        string? caption = null,
        MessageBoxPromptOptions? prompt = null,
        MessageBoxIcon icon = MessageBoxIcon.Question,
        CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("A prompt was asked for.");

    private void Count()
    {
        Calls++;

        if (Strict)
            throw new InvalidOperationException("A message box was asked for.");
    }
}
