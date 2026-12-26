using CustomMessageBox.WPF;
using DarkUI.WPF;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Threading;
using TombEditor.Features.Dialogs.Operation;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// Presses the buttons of the message boxes and the dialogs that an action opens, in the order of the answers, and tells what the user would have seen. The window of a running operation takes no answer: it is
/// left alone until the operation has ended and is closed then, unless it closes by itself.
/// </summary>
/// <remarks>A dialog of the system, such as the one that asks for a file, is no window of the application and cannot be answered.</remarks>
internal sealed class DialogAnswers : IDisposable
{
    private const string NoAnswer = "no answer";

    private static DialogAnswers? s_current;

    private readonly Queue<string> _answers;
    private readonly Action<string> _write;

    static DialogAnswers()
        => EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler(static (sender, _) => s_current?.OnOpened((Window)sender)));

    /// <summary>Starts to answer.</summary>
    /// <param name="answers">The text of the button to press in each box or dialog, or <c>X</c> for the button that closes the window.</param>
    /// <param name="write">Takes a line for each window that opens and for each operation that ends and leaves its window open.</param>
    public DialogAnswers(IEnumerable<string> answers, Action<string> write)
    {
        _answers = new(answers);
        _write = write;
        s_current = this;
        Application.Current.DispatcherUnhandledException += OnFailedOperation;
    }

    /// <summary>Gets the answers that no window asked for.</summary>
    public IReadOnlyCollection<string> Left => _answers;

    public void Dispose()
    {
        s_current = null;
        Application.Current.DispatcherUnhandledException -= OnFailedOperation;
    }

    private void OnOpened(Window window)
    {
        if (ShownView.Find<OperationDialogWindow>(window).FirstOrDefault()?.DataContext is OperationDialogWindowViewModel operation)
        {
            _write($"operation '{operation.Title}'");
            CloseWhenDone(window, operation);
            return;
        }

        bool isAnswered = _answers.TryDequeue(out string? answer);

        _write($"{Describe(window)} -> {(isAnswered ? answer : NoAnswer)}");

        // After the window has opened, so that it is closed as the user closes it.
        window.Dispatcher.BeginInvoke(() => Press(window, answer), DispatcherPriority.ApplicationIdle);
    }

    private static string Describe(Window window)
    {
        if (window is not CMessageBox)
            return $"dialog '{window.Title}'";

        string buttons = string.Join(", ", Buttons(window).Select(static button => $"{TextOf(button)}{(button.IsDefault ? "*" : null)}"));

        return $"box '{window.Title}' [{buttons}] {MessageOf(window)}";
    }

    private static string MessageOf(Window window)
        => string.Join(" ", ShownView.Find<TextBlock>(window).Select(static block => block.Text).Except(Buttons(window).Select(TextOf)).Except([window.Title])).ReplaceLineEndings("|");

    private void Press(Window window, string? answer)
    {
        Button? pressed = Buttons(window).FirstOrDefault(button => TextOf(button) == answer);

        if (pressed is not null)
        {
            Invoke(pressed);
            return;
        }

        if (answer is not (null or "X"))
            _write($"no button '{answer}', only {string.Join(", ", Buttons(window).Select(TextOf))}");

        window.Close();
    }

    private void CloseWhenDone(Window window, OperationDialogWindowViewModel operation)
    {
        var timer = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromMilliseconds(20.0) };

        timer.Tick += (_, _) =>
        {
            if (operation.State == OperationState.Running)
                return;

            timer.Stop();

            if (!window.IsVisible)
                return;

            // The other lines come from the background and may still be on their way.
            _write($"operation ended: {operation.State}{string.Concat(operation.LogEntries.Where(static entry => entry.Severity is StatusSeverity.Error).Select(static entry => "|" + entry.Text))}");
            Invoke(Buttons(window).First(static button => button.IsEnabled));
        };
        timer.Start();
    }

    // The window of an operation that failed throws the exception again in a debug build, after it has shown it.
    private static void OnFailedOperation(object sender, DispatcherUnhandledExceptionEventArgs e)
        => e.Handled = true;

    private static IEnumerable<Button> Buttons(Window window)
        => ShownView.Find<Button>(window).Where(static button => button.IsVisible && TextOf(button).Length > 0);

    private static string TextOf(Button button)
        => string.Concat(ShownView.Find<TextBlock>(button).Select(static block => block.Text));

    private static void Invoke(Button button)
        => ((IInvokeProvider)new ButtonAutomationPeer(button)).Invoke();
}
