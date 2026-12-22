using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace WadTool.Tests.Infrastructure;

/// <summary>
/// Answers the next message box that opens on the UI thread of the tests, as a user who clicks one of its buttons. The boxes of <c>UserDialogs</c> are windows that block the
/// code that opens them, so the answer is prepared before that code runs.
/// </summary>
internal sealed class MessageBoxAnswer : IDisposable
{
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(10) };

    // A box takes the main window as its owner, which has to be shown. The one of the test application can be a window that another test only made.
    private readonly Window _owner = new() { Width = 100.0, Height = 100.0, Left = -10000.0, Top = -10000.0, ShowActivated = false, ShowInTaskbar = false };
    private readonly Window? _previousMainWindow = Application.Current.MainWindow;

    /// <summary>Waits for a message box and clicks a button of it.</summary>
    /// <param name="button">The text of the button.</param>
    public MessageBoxAnswer(string button)
    {
        _owner.Show();
        Application.Current.MainWindow = _owner;

        _timer.Tick += (_, _) => Answer(button);
        _timer.Start();
    }

    /// <summary>Gets the text of the box that was answered, or <see langword="null"/> while none was.</summary>
    public string? Text { get; private set; }

    public void Dispose()
    {
        _timer.Stop();
        Application.Current.MainWindow = _previousMainWindow;
        _owner.Close();
    }

    private void Answer(string button)
    {
        var box = Application.Current.Windows.OfType<Window>().FirstOrDefault(static window => window.IsLoaded && window.GetType().Assembly == typeof(CustomMessageBox.WPF.CMessageBox).Assembly);

        if (box is null)
            return;

        _timer.Stop();
        Text = TextOf(LogicalTree.Descendants(box).OfType<ContentPresenter>().First().Content);

        LogicalTree.Descendants(box).OfType<Button>().Single(candidate => TextOf(candidate.Content)?.Replace("_", string.Empty, StringComparison.Ordinal) == button)
            .RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    }

    private static string? TextOf(object? content)
        => content is TextBlock block ? block.Text : content as string;
}
