using System;
using System.Collections.Generic;
using TombLib.Services;
using TombLib.Wad;
using TombLib.WPF.Services.Abstract;
using WadTool.Services;

namespace WadTool.Tests;

/// <summary>
/// The dialogs of the program with the answers a test sets, and a count of the requests. A strict instance fails on every request, which is how a test
/// proves that a command of the kind Action or Query never opens a dialog.
/// </summary>
internal sealed class TestWadToolDialogs : IWadToolDialogs
{
    public bool Strict { get; set; }

    public int Calls { get; private set; }

    public DialogChoice SaveAnswer { get; set; } = DialogChoice.No;

    public string? OpenPath { get; set; }

    public string? SavePath { get; set; }

    public bool DeleteAnswer { get; set; } = true;

    public List<string> Requests { get; } = [];

    public List<IReadOnlyList<IWadObjectId>> Selected { get; } = [];

    public IWindowOwner Owner { get; } = new NoOwner();

    public DialogChoice AskToSaveChanges()
    {
        Count(nameof(AskToSaveChanges));

        return SaveAnswer;
    }

    public bool ConfirmDeleteObjects()
    {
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

    public void SelectInDestinationTree(IReadOnlyList<IWadObjectId> ids)
    {
        Count(nameof(SelectInDestinationTree));
        Selected.Add(ids);
    }

    public void RequestClose()
        => Count(nameof(RequestClose));

    public void ShowOptions()
        => Count(nameof(ShowOptions));

    public void ShowAbout()
        => Count(nameof(ShowAbout));

    public void ShowAnimatedTextures()
        => Count(nameof(ShowAnimatedTextures));

    public void ShowMeshEditor(IWadObjectId? focusObjectId)
        => Count(nameof(ShowMeshEditor));

    private void Count(string request)
    {
        Calls++;
        Requests.Add(request);

        if (Strict)
            throw new InvalidOperationException("A dialog was asked for: " + request);
    }

    private sealed class NoOwner : IWindowOwner
    {
        public nint Handle => 0;
    }
}

/// <summary>Makes the preview panel of the main window without the rendering device, so a test can build the window on a machine with no graphics.</summary>
internal sealed class TestPreviewPanelFactory : IPreviewPanelFactory
{
    public WadTool.Controls.PanelRenderingMainPreview Create(Configuration configuration)
        => new() { Configuration = configuration };
}

/// <summary>The message boxes of the program with a count of the calls. A strict instance fails on every call.</summary>
internal sealed class TestMessages : IMessageService
{
    public bool Strict { get; set; }

    public int Calls { get; private set; }

    public List<string> Errors { get; } = [];

    public void ShowInformation(string message, string caption = "Information")
        => Count();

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

    private void Count()
    {
        Calls++;

        if (Strict)
            throw new InvalidOperationException("A message box was asked for.");
    }
}
