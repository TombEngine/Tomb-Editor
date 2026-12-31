#nullable enable

using Microsoft.Extensions.DependencyInjection;
using Nickelony.Toolkit.Dialogs;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.WPF.Dialogs;
using WadTool.Features.Dialogs.AnimCommandsEditor;
using WadTool.Features.Dialogs.StateChangesEditor;
using WadTool.Sessions;

namespace WadTool.Editors;

/// <summary>
/// The modeless tool windows of one editor (the anim commands and state changes editors of the animation editor), a service of its editor session: they stay usable beside the
/// editor, and the ones still open close when the editor closes, so no tool window outlives the editor it is bound to.
/// </summary>
public sealed class EditorToolWindows : IDisposable
{
    private readonly DialogHost _dialogs;
    private readonly List<IDialogViewModel<bool>> _open = [];

    /// <summary>Initializes a new instance of the <see cref="EditorToolWindows"/> class.</summary>
    /// <param name="session">The editor session that owns the windows; taking it keeps the service out of every scope of another kind.</param>
    /// <param name="dialogs">The dialog host, which shows the windows.</param>
    public EditorToolWindows(EditorSession session, DialogHost dialogs)
    {
        Session = session;
        _dialogs = dialogs;
    }

    /// <summary>Gets the editor session that owns the windows.</summary>
    public EditorSession Session { get; }

    /// <summary>Gets the tool windows of an editor session.</summary>
    /// <param name="session">The editor session.</param>
    /// <returns>The tool windows, which the session makes at the first call.</returns>
    public static EditorToolWindows Of(EditorSession session)
        => session.Services.GetRequiredService<EditorToolWindows>();

    /// <summary>Gets the open tool window of a view model type that this editor showed, or <see langword="null"/> when none is open.</summary>
    /// <typeparam name="TViewModel">The view model of the window.</typeparam>
    public TViewModel? Find<TViewModel>()
        where TViewModel : class, IDialogViewModel<bool>
        => _open.OfType<TViewModel>().FirstOrDefault();

    /// <summary>Brings an open tool window forward.</summary>
    /// <param name="viewModel">The view model of the window.</param>
    /// <returns><see langword="false"/> when the window is not open.</returns>
    public bool Activate(IDialogViewModel<bool> viewModel)
        => _dialogs.ActivateTool(viewModel);

    /// <summary>Shows a tool window beside the editor and returns at once.</summary>
    /// <param name="viewModel">The view model of the window.</param>
    /// <param name="owner">The window or the owner handle that owns it.</param>
    public void Show(IDialogViewModel<bool> viewModel, object? owner)
    {
        _open.Add(viewModel);
        _dialogs.ShowTool(viewModel, owner, () => _open.Remove(viewModel));
    }

    /// <summary>Saves what is open in the tool windows, for an editor that closes with OK.</summary>
    public void AcceptOpenChanges()
    {
        EndStateChangeEdit();
        Find<AnimCommandsEditorWindowViewModel>()?.Accept();
    }

    /// <summary>Asks about what is open in the tool windows, before the editor asks about its own changes.</summary>
    /// <returns><see langword="false"/> when the user wants to go on editing.</returns>
    public bool AskAboutOpenChanges()
    {
        EndStateChangeEdit();

        return Find<AnimCommandsEditorWindowViewModel>()?.TryClose() != false;
    }

    // The state changes are saved with each cell, so only the cell that is still edited is open.
    private void EndStateChangeEdit()
        => _ = Find<StateChangesEditorWindowViewModel>()?.CanClose();

    /// <summary>Closes every tool window of the editor that is still open.</summary>
    public void CloseAll()
    {
        foreach (IDialogViewModel<bool> viewModel in _open.ToList())
            _ = _dialogs.CloseTool(viewModel);
    }

    /// <summary>Closes the tool windows that are still open; the editor session calls it when it ends.</summary>
    public void Dispose()
        => CloseAll();
}
