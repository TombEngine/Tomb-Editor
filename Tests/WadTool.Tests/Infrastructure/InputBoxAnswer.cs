using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using TombLib.WPF.ViewModels;

namespace WadTool.Tests.Infrastructure;

/// <summary>Answers the next input box that opens on the UI thread of the tests with a text and OK. The box blocks the code that opens it, so the answer is prepared before that code runs.</summary>
internal sealed class InputBoxAnswer : IDisposable
{
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(10) };

    /// <summary>Waits for an input box and answers it.</summary>
    /// <param name="text">The text.</param>
    public InputBoxAnswer(string text)
    {
        _timer.Tick += (_, _) => Answer(text);
        _timer.Start();
    }

    /// <summary>Gets a value indicating whether a box was answered.</summary>
    public bool WasAsked { get; private set; }

    /// <inheritdoc/>
    public void Dispose() => _timer.Stop();

    private void Answer(string text)
    {
        var box = Application.Current.Windows.OfType<Window>()
            .Where(static window => window.IsLoaded)
            .Select(static window => window.DataContext as InputBoxWindowViewModel ?? (window.Content as FrameworkElement)?.DataContext as InputBoxWindowViewModel)
            .FirstOrDefault(static box => box is not null);

        if (box is null)
            return;

        _timer.Stop();
        WasAsked = true;
        box.Value = text;
        box.ConfirmCommand.Execute(null);
    }
}
