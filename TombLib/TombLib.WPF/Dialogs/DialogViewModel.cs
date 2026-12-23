using CommunityToolkit.Mvvm.ComponentModel;
using Nickelony.Toolkit.Dialogs;
using System;
using TombLib.WPF.Services;

namespace TombLib.WPF.Dialogs;

/// <summary>
/// The base of an editor dialog view model whose dialog ends with accepted or not accepted.
/// </summary>
/// <remarks>
/// The view of such a dialog has the buttons of its own, so it is registered unframed and the view model needs no accept or cancel command of
/// the frame. The title is read from the localization key <c>Title</c> of the view model, which a view model replaces by setting
/// <see cref="Title"/>.
/// </remarks>
public abstract class DialogViewModel : ObservableObject, IDialogViewModel<bool>
{
    private string? _title;
    private bool? _dialogResult;

    /// <summary>Creates a view model with the title that its localization keys give.</summary>
    protected DialogViewModel()
    {
        var localization = new LocalizationService().WithKeysFor(this);

        _title = localization.TryGet("Title", out string? title) ? title : null;
    }

    /// <inheritdoc/>
    public event EventHandler<CloseRequestedEventArgs<bool>>? CloseRequested;

    /// <summary>
    /// Occurs once the window of the dialog is on screen, before it draws its first frame, so the view finishes the layout of that window there.
    /// </summary>
    public event EventHandler? Opened;

    /// <summary>
    /// Occurs when the user closes the window of the dialog, before <see cref="CanClose"/> is asked, so the view hands over an input that is not finished yet.
    /// </summary>
    public event EventHandler? Closing;

    /// <inheritdoc/>
    public bool DismissedResult => false;

    /// <inheritdoc/>
    public string? Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    /// <summary>
    /// Gets what the dialog ended with: <see langword="true"/> when it was accepted, <see langword="false"/> when the view model canceled it, and
    /// <see langword="null"/> while it is open or when the user closed its window.
    /// </summary>
    public bool? DialogResult
    {
        get => _dialogResult;
        private set => SetProperty(ref _dialogResult, value);
    }

    /// <inheritdoc/>
    public virtual bool CanClose()
        => true;

    /// <inheritdoc/>
    /// <remarks>Raises <see cref="Closing"/> first. The window asks here; the view model itself calls <see cref="CanClose"/>.</remarks>
    bool IDialogViewModel.CanClose()
    {
        Closing?.Invoke(this, EventArgs.Empty);

        return CanClose();
    }

    /// <inheritdoc/>
    /// <remarks>Raises <see cref="Opened"/>.</remarks>
    public void OnOpened()
        => Opened?.Invoke(this, EventArgs.Empty);

    /// <inheritdoc/>
    public virtual void OnClosed() { }

    /// <summary>
    /// Records what the dialog ended with when the user closes its window and the view model decides that this accepts or cancels it, which
    /// <see cref="CanClose"/> does before the window closes.
    /// </summary>
    /// <param name="accepted"><see langword="true"/> for an accepted dialog.</param>
    protected void RecordResult(bool accepted)
        => DialogResult = accepted;

    /// <summary>Ends the dialog, so the call that showed it returns <paramref name="accepted"/>.</summary>
    /// <param name="accepted"><see langword="true"/> for an accepted dialog.</param>
    protected void RequestClose(bool accepted)
    {
        DialogResult = accepted;
        CloseRequested?.Invoke(this, new CloseRequestedEventArgs<bool>(accepted));
    }
}
