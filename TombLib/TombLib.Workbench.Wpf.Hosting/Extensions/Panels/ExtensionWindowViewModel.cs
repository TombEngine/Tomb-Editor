using System;
using System.Windows;
using TombLib.WPF.Dialogs;

namespace TombLib.Workbench.Wpf.Extensions.Panels;

/// <summary>
/// A window of the program with content of an extension.
/// </summary>
public sealed class ExtensionWindowViewModel : DialogViewModel
{
    private readonly Func<bool>? _canClose;
    private readonly Action<bool> _closed;

    private bool _isOpen;
    private bool _isEnded;
    private bool? _closeAsked;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExtensionWindowViewModel"/> class.
    /// </summary>
    /// <param name="title">The title.</param>
    /// <param name="content">The content.</param>
    /// <param name="closed">Is called once when the window has closed, with whether it was accepted.</param>
    /// <param name="canClose">Is asked when the user closes the window, or <see langword="null"/>.</param>
    public ExtensionWindowViewModel(string title, ExtensionContent content, Action<bool> closed, Func<bool>? canClose = null)
    {
        Title = title;
        Content = content;
        _closed = closed;
        _canClose = canClose;

        Opened += (_, _) =>
        {
            _isOpen = true;

            if (_closeAsked is { } isAccepted)
                RequestClose(isAccepted);
        };
    }

    /// <summary>Gets the content.</summary>
    public ExtensionContent Content { get; }

    /// <summary>Gets the first size of the window, or <see langword="null"/> for a window that is as large as its content.</summary>
    public Size? Size { get; init; }

    /// <summary>Gets a value indicating whether the user can change the size.</summary>
    public bool CanResize { get; init; } = true;

    /// <summary>Gets whether the window closes because the main window has closed, so nobody can keep it open.</summary>
    public bool IsClosedWithOwner { get; private set; }

    /// <summary>
    /// Closes the window without asking. One that is not open yet closes when it opens.
    /// </summary>
    /// <param name="isAccepted">Whether it was accepted.</param>
    public void Close(bool isAccepted)
    {
        if (_isEnded)
            return;

        _closeAsked = isAccepted;

        if (_isOpen)
            RequestClose(isAccepted);
    }

    /// <summary>
    /// Tells at once that the window has closed, when it is gone and only the notice about it is still to come.
    /// </summary>
    public void EndIfClosed()
    {
        if (_isOpen && Window.GetWindow(Content) is null)
            OnClosed();
    }

    /// <inheritdoc />
    public override bool CanClose()
    {
        IsClosedWithOwner = Window.GetWindow(Content)?.Owner is { } owner && PresentationSource.FromVisual(owner) is null;

        return IsClosedWithOwner || _canClose?.Invoke() != false;
    }

    /// <inheritdoc />
    public override void OnClosed()
    {
        if (_isEnded)
            return;

        _isEnded = true;
        _closed(DialogResult == true);
    }
}
