using Nickelony.Toolkit.AsyncCoordination.Threading;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.Modal;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Workbench.Dialogs;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Features.Pickers;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Shows the questions of the extensions with the message boxes and the dialogs that the program has.
/// </summary>
/// <param name="boxes">Shows messages, named answers and the question for a text.</param>
/// <param name="getDialogs">Gets what shows a list. It is asked when there is a list to show, so a program without windows can have the service too.</param>
/// <param name="program">Tells whether the program is ready.</param>
/// <param name="text">The language of the user.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> when the program has none.</param>
public sealed class QuestionWindows(IMessageBoxService boxes, Func<DialogHost> getDialogs, ExtensionProgram program, ILocalizationService text, IUiDispatcher? dispatcher = null) : IQuestionWindows
{
    private const int NoAnswer = -1;

    // The window class of all dialogs of Windows.
    private const string DialogClass = "#32770";

    private static Window? MainWindow => DialogOwner.GetWindow() ?? Application.Current?.MainWindow;

    /// <inheritdoc />
    public object? GetWaitingWindow()
        => ComponentDispatcher.IsThreadModal ? Application.Current?.Windows.Cast<Window>().Where(CanBeUsed).OrderByDescending(static window => window.IsActive).FirstOrDefault() : null;

    /// <inheritdoc />
    public string? GetBusyReason(object? window)
    {
        if (!program.IsReady)
            return text.Format("~TombLib.Extensions.ProgramStarts", program.Name);

        // A message box of Windows is no modal window of WPF, but it disables the window that it belongs to.
        bool isWaiting = window is Window { IsVisible: true } waiting
            ? !CanBeUsed(waiting)
            : ComponentDispatcher.IsThreadModal || (MainWindow is { IsVisible: true } owner && !CanBeUsed(owner));

        return isWaiting ? text["~TombLib.Extensions.WindowOpen"] : null;
    }

    /// <inheritdoc />
    public async Task<string?> ShowAsync(string title, Question question, object? window, CancellationToken cancellationToken)
    {
        // The boxes and the list belong to the registered owner, so for the time of the question that is the window over which it comes.
        IntPtr registered = DialogOwner.Handle;
        Window? waiting = window is Window { IsVisible: true } shown ? shown : null;

        if (waiting is not null)
            DialogOwner.Register(new WindowInteropHelper(waiting).Handle);

        try
        {
            return await ShowAsync(title, question, cancellationToken);
        }
        finally
        {
            if (waiting is not null)
                DialogOwner.Register(registered);
        }
    }

    private static bool CanBeUsed(Window window)
        => window.IsVisible && IsWindowEnabled(new WindowInteropHelper(window).Handle);

    private async Task<string?> ShowAsync(string title, Question question, CancellationToken cancellationToken)
    {
        string? answer = question switch
        {
            MessageQuestion item => await ShowMessageAsync(title, item, cancellationToken),
            AnswerQuestion item => await ShowAnswersAsync(title, item, cancellationToken),
            TextQuestion item => await ShowTextAsync(title, item, cancellationToken),
            ChoiceQuestion item => ShowChoices(title, item, cancellationToken),
            FileQuestion item => ShowFiles(title, item, cancellationToken),
            _ => throw new ArgumentException($"The program does not know the question {question.GetType().Name}.", nameof(question))
        };

        cancellationToken.ThrowIfCancellationRequested();

        return answer;
    }

    private async Task<string> ShowMessageAsync(string title, MessageQuestion question, CancellationToken cancellationToken)
    {
        MessageBoxIcon icon = question.Kind switch
        {
            MessageKind.Error => MessageBoxIcon.Error,
            MessageKind.Warning => MessageBoxIcon.Warning,
            _ => MessageBoxIcon.Information
        };

        _ = await boxes.ShowAsync(question.Text, title, icon, [new MessageBoxButton<int>(text["~Common.OK"], 0, ModalButtonRoles.Default | ModalButtonRoles.Cancel)], cancellationToken);

        return string.Empty;
    }

    private async Task<string?> ShowAnswersAsync(string title, AnswerQuestion question, CancellationToken cancellationToken)
    {
        string suggested = question.Suggested ?? question.Answers[0].Value;

        // An underscore marks the key of a button, and a title of an extension has none.
        IEnumerable<MessageBoxButton<int>> buttons = question.Answers.Select((answer, index) =>
            new MessageBoxButton<int>(answer.Title.Replace("_", "__", StringComparison.Ordinal), index, answer.Value == suggested ? ModalButtonRoles.Default : ModalButtonRoles.None));

        int chosen = await boxes.ShowAsync(
            question.Text, title, question.IsWarning ? MessageBoxIcon.Warning : MessageBoxIcon.Question,
            [.. buttons, new MessageBoxButton<int>(text["~Common.Cancel"], NoAnswer, ModalButtonRoles.Cancel)], cancellationToken);

        return chosen == NoAnswer ? null : question.Answers[chosen].Value;
    }

    private async Task<string?> ShowTextAsync(string title, TextQuestion question, CancellationToken cancellationToken)
    {
        MessageBoxPromptOptions prompt = MessageBoxPromptOptions.Default with
        {
            InitialValue = question.Suggested,

            // An empty text keeps the button gray and shows no message.
            Validate = question.AllowsEmpty ? null : static value => string.IsNullOrWhiteSpace(value) ? string.Empty : null
        };

        return (await boxes.PromptAsync(question.Text, title, prompt, MessageBoxIcon.None, cancellationToken)).Text;
    }

    private string? ShowChoices(string title, ChoiceQuestion question, CancellationToken cancellationToken)
    {
        int suggested = Math.Max(question.Choices.Select(static choice => choice.Value).ToList().IndexOf(question.Suggested ?? string.Empty), 0);
        var viewModel = new ComboPickerDialogViewModel(title, question.Text, [.. question.Choices.Select(static choice => choice.Title)], suggested);

        using IDisposable closer = CloseWhenCancelled(() => getDialogs().CloseTool(viewModel), cancellationToken);

        return getDialogs().ShowModal(viewModel) && viewModel.SelectedIndex >= 0 ? question.Choices[viewModel.SelectedIndex].Value : null;
    }

    private string? ShowFiles(string title, FileQuestion question, CancellationToken cancellationToken)
    {
        using IDisposable closer = CloseWhenCancelled(CloseDialogsOfWindows, cancellationToken);

        return FileDialogs.Pick($"{title}: {question.Text}", question.Kind, question.Types, question.Suggested, MainWindow);
    }

    private Closer CloseWhenCancelled(Action close, CancellationToken cancellationToken)
        => new(close, dispatcher, cancellationToken);

    // The dialogs of Windows have no way to be closed by the program but the message that their X sends. No other window was in front when the question came, so every dialog of the thread belongs to it: the picker itself,
    // or its own question whether a file is replaced, which has to go first.
    private static void CloseDialogsOfWindows()
    {
        const uint CloseMessage = 0x10;

        _ = EnumThreadWindows(GetCurrentThreadId(), static (window, parameter) =>
        {
            var name = new StringBuilder(DialogClass.Length + 2);

            if (GetClassName(window, name, name.Capacity) > 0 && name.ToString() == DialogClass && IsWindowVisible(window) && IsWindowEnabled(window))
                _ = PostMessage(window, CloseMessage, IntPtr.Zero, IntPtr.Zero);

            return true;
        }, IntPtr.Zero);
    }

    private delegate bool WindowVisitor(IntPtr window, IntPtr parameter);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumThreadWindows(uint thread, WindowVisitor visitor, IntPtr parameter);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(IntPtr window);

    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    // The token can be cancelled before the window is there, and a dialog of Windows can have a question of its own in front, so it is tried until the window is gone.
    private sealed class Closer : IDisposable
    {
        private readonly CancellationTokenRegistration _registration;
        private volatile bool _isClosed;

        public Closer(Action close, IUiDispatcher? dispatcher, CancellationToken cancellationToken)
            => _registration = cancellationToken.Register(() => _ = Task.Run(async () =>
            {
                while (!_isClosed && dispatcher is not null)
                {
                    dispatcher.Post(() =>
                    {
                        if (!_isClosed)
                            close();
                    });

                    await Task.Delay(TimeSpan.FromMilliseconds(100));
                }
            }));

        public void Dispose()
        {
            _isClosed = true;
            _registration.Dispose();
        }
    }
}
