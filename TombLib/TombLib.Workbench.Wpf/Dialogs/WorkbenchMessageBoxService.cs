using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DarkUI.WPF;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.MessageBox.Wpf;
using TombLib.Icons;
using TombLib.Workbench.Dialogs;
using TombLib.WPF;

namespace TombLib.Workbench.Wpf.Dialogs;

/// <summary>
/// <see cref="IMessageBoxService"/> over <c>Nickelony.Toolkit.MessageBox.Wpf</c>, in the DarkUI look.
/// </summary>
/// <remarks>
/// <para>
/// The look comes from the theme bridge (the colours of <c>MessageBoxContent</c>) and from the DarkUI window style that the box
/// takes in place of the system frame (<see cref="WindowStyleKey"/>), so a box follows Dark, Black, Light and Classic.
/// </para>
/// <para>
/// A call from another thread is marshalled to the dispatcher of the application (or the one given in the options), and a call
/// with no dispatcher at all, from a thread that owns none, throws <see cref="InvalidOperationException"/> instead of showing a
/// window on a thread that does not pump. A WPF box is a modal window, so the call returns when the user has answered, and the UI
/// thread keeps pumping while it waits (this is not a block on a task). The service holds no state apart from
/// <see cref="Labels"/>, which the studio assigns again after a language switch.
/// </para>
/// <para>
/// The name carries the prefix because <c>TombLib.WPF.Services.MessageBoxService</c> (the <c>IMessageService</c> of the old studio) is
/// another type, and a composition root that imports both namespaces needs no alias.
/// </para>
/// </remarks>
public sealed class WorkbenchMessageBoxService : IMessageBoxService
{
    /// <summary>
    /// Gets the key of the DarkUI window style (<c>DarkUI.WPF</c> <c>Window.xaml</c>), which a box takes through
    /// <see cref="MessageBoxWindowOptions.WindowStyleOverrideKey"/> because an implicit window style never reaches the box's type.
    /// </summary>
    public const string WindowStyleKey = "CustomWindowStyle";

    // The icons of Tomb Editor (TombLib.Icons) replace the system icons of the boxes: the old Windows question mark does not belong on a dark dialog.
    private const string QuestionIcon = "Misc/DarkUI/question";
    private const string ErrorIcon = "Misc/DarkUI/error";
    private const string WarningIcon = "Misc/DarkUI/warning";
    private const string InformationIcon = "Misc/DarkUI/info";

    private readonly WorkbenchMessageBoxServiceOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkbenchMessageBoxService"/> class.
    /// </summary>
    /// <param name="options">The owner, labels and presentation, or <see langword="null"/> for the defaults.</param>
    public WorkbenchMessageBoxService(WorkbenchMessageBoxServiceOptions? options = null)
    {
        _options = options ?? new WorkbenchMessageBoxServiceOptions();
        Labels = _options.Labels ?? MessageBoxLabels.Default;
    }

    /// <summary>Gets or sets the texts of the preset buttons.</summary>
    public MessageBoxLabels Labels { get; set; }

    /// <inheritdoc />
    public Task<MessageBoxOutcome> ShowAsync(
        string message,
        string? caption = null,
        MessageBoxButtons buttons = MessageBoxButtons.OK,
        MessageBoxIcon icon = MessageBoxIcon.None,
        MessageBoxDefaultButton defaultButton = MessageBoxDefaultButton.None,
        CancellationToken cancellationToken = default)
    {
        return ShowCoreAsync(
            (owner, options) => MessageBoxWindow.ShowAsync(owner, message, caption, buttons, icon, defaultButton, options),
            cancellationToken);
    }

    /// <inheritdoc />
    public Task<TOutcome> ShowAsync<TOutcome>(
        string message,
        string? caption,
        MessageBoxIcon icon,
        IReadOnlyList<MessageBoxButton<TOutcome>> buttons,
        CancellationToken cancellationToken = default)
        where TOutcome : struct
    {
        return ShowCoreAsync((owner, options) => MessageBoxWindow.ShowAsync(owner, message, caption, icon, buttons, options), cancellationToken);
    }

    /// <inheritdoc />
    public Task<MessageBoxPromptResult> PromptAsync(
        string message,
        string? caption = null,
        MessageBoxPromptOptions? prompt = null,
        MessageBoxIcon icon = MessageBoxIcon.Question,
        CancellationToken cancellationToken = default)
    {
        return ShowCoreAsync((owner, options) => MessageBoxWindow.PromptAsync(owner, message, caption, icon, prompt, options), cancellationToken);
    }

    // A thread that owns no dispatcher must not get one made for it: Dispatcher.CurrentDispatcher would create a dispatcher that nothing
    // pumps and show the window on that thread.
    private Dispatcher GetDispatcher()
        => _options.Dispatcher
            ?? Application.Current?.Dispatcher
            ?? Dispatcher.FromThread(Thread.CurrentThread)
            ?? throw new InvalidOperationException("A message box needs the dispatcher of the UI thread: create the WPF Application first, or give the service the dispatcher in its options.");

    private async Task<T> ShowCoreAsync<T>(Func<Window?, MessageBoxWindowOptions, Task<T>> show, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Dispatcher dispatcher = GetDispatcher();

        if (!dispatcher.CheckAccess())
            return await await dispatcher.InvokeAsync(() => ShowCoreAsync(show, cancellationToken));

        using var closer = new CancellationCloser(dispatcher, cancellationToken);

        Window? owner = _options.GetOwner?.Invoke();
        T result = await show(owner, CreateOptions(owner, closer));

        if (closer.WasClosedByCancellation)
            throw new OperationCanceledException(cancellationToken);

        return result;
    }

    // The box of a prompt has a text box that the package leaves in the look of the platform; it takes the DarkUI text box style once the content is loaded, and so follows
    // the four palettes, its focus and its selection.
    private static void ThemeInput(MessageBoxContent content)
    {
        content.Loaded += (_, _) =>
        {
            foreach (TextBox box in FindTextBoxes(content))
                box.SetResourceReference(FrameworkElement.StyleProperty, typeof(TextBox));
        };
    }

    private static IEnumerable<TextBox> FindTextBoxes(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, i);

            if (child is TextBox box)
                yield return box;

            foreach (TextBox inner in FindTextBoxes(child))
                yield return inner;
        }
    }

    private MessageBoxWindowOptions CreateOptions(Window? owner, CancellationCloser closer)
        => MessageBoxWindow.DefaultOptions with
        {
            Labels = Labels,

            // A box that a token closes must be a window: the overlay lives inside the owner window, which the closer must never close.
            Presentation = closer.IsCancelable ? MessageBoxPresentationMode.Window : _options.Presentation,

            OwnerHandle = owner is null ? _options.GetOwnerHandle?.Invoke() ?? DialogOwner.Handle : 0,
            WindowStyleOverrideKey = Application.Current?.TryFindResource(WindowStyleKey) is Style ? WindowStyleKey : null,
            QuestionIconOverride = IconSources.Load(QuestionIcon),
            ErrorIconOverride = IconSources.Load(ErrorIcon),
            WarningIconOverride = IconSources.Load(WarningIcon),
            InformationIconOverride = IconSources.Load(InformationIcon),
            ConfigureContent = content =>
            {
                closer.Attach(content);
                ThemeInput(content);
            }
        };

    // Closes the box window when the token is canceled. The window is known once the content loaded into it.
    private sealed class CancellationCloser : IDisposable
    {
        private readonly Dispatcher _dispatcher;
        private readonly CancellationTokenRegistration _registration;

        private MessageBoxWindow? _window;
        private bool _isCanceled;

        public CancellationCloser(Dispatcher dispatcher, CancellationToken token)
        {
            _dispatcher = dispatcher;
            IsCancelable = token.CanBeCanceled;
            _registration = token.Register(HandleCanceled);
        }

        public bool IsCancelable { get; }

        public bool WasClosedByCancellation { get; private set; }

        public void Attach(MessageBoxContent content)
        {
            content.Loaded += (_, _) =>
            {
                _window = Window.GetWindow(content) as MessageBoxWindow;

                if (_isCanceled)
                    Close();
            };
        }

        public void Dispose()
            => _registration.Dispose();

        private void HandleCanceled()
        {
            _isCanceled = true;
            _dispatcher.BeginInvoke(Close);
        }

        private void Close()
        {
            if (_window is not { } window || WasClosedByCancellation)
                return;

            WasClosedByCancellation = true;
            window.Close();
        }
    }
}
