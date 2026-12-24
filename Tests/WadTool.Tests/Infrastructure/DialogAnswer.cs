using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using TombLib.WPF.Dialogs;

namespace WadTool.Tests.Infrastructure;

/// <summary>Answers the next dialog of a view model that opens on the UI thread of the tests. The dialog blocks the code that opens it, so the answer is prepared before that code runs.</summary>
/// <typeparam name="TViewModel">The view model of the dialog.</typeparam>
internal class DialogAnswer<TViewModel> : IDisposable
    where TViewModel : DialogViewModel
{
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(10) };
    private readonly Action<TViewModel> _answer;

    /// <summary>Waits for the dialog and answers it.</summary>
    /// <param name="answer">Fills the dialog in and closes it.</param>
    public DialogAnswer(Action<TViewModel> answer)
    {
        _answer = answer;
        _timer.Tick += (_, _) => Answer();
        _timer.Start();
    }

    /// <summary>Gets a value indicating whether a dialog was answered.</summary>
    public bool WasAsked { get; private set; }

    /// <inheritdoc/>
    public void Dispose() => _timer.Stop();

    private void Answer()
    {
        TViewModel? dialog = Application.Current.Windows.OfType<Window>()
            .Where(static window => window.IsLoaded)
            .Select(static window => window.DataContext as TViewModel ?? (window.Content as FrameworkElement)?.DataContext as TViewModel)
            .FirstOrDefault(static dialog => dialog is not null);

        if (dialog is null)
            return;

        _timer.Stop();
        WasAsked = true;
        _answer(dialog);
    }
}
