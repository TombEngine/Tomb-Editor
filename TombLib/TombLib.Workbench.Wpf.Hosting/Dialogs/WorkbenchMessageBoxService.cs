using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using DarkUI.WPF;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.MessageBox.Wpf;
using Nickelony.Toolkit.Modal;
using Nickelony.Toolkit.Modal.Wpf;
using Nickelony.Toolkit.Windowing;
using TombLib.Icons;
using TombLib.Workbench.Dialogs;
using TombLib.WPF;

namespace TombLib.Workbench.Wpf.Dialogs;

/// <summary>
/// <see cref="IMessageBoxService"/> over <c>Nickelony.Toolkit.MessageBox.Wpf</c>, in the DarkUI look.
/// </summary>
/// <remarks>
/// <para>
/// The look comes from the theme bridge (the colors of <c>MessageBoxContent</c>) and from the DarkUI window style that the box
/// takes in place of the system frame (<see cref="WindowStyleResourceKey"/>), so a box follows Dark, Black, Light and Classic.
/// </para>
/// <para>
/// A call from another thread is marshaled to the dispatcher of the application (or the one given in the options), and a call
/// with no dispatcher at all, from a thread that owns none, throws <see cref="InvalidOperationException"/> instead of showing a
/// window on a thread that does not pump. A WPF box is a modal window, so the call returns when the user has answered, and the UI
/// thread keeps pumping while it waits (this is not a block on a task). The service holds no state apart from
/// <see cref="Labels"/>, which the studio assigns again after a language switch.
/// </para>
/// <para>
/// The name carries the prefix because <c>TombLib.WPF.Services.MessageBoxService</c> (the <c>IMessageService</c> of TombLib.WPF) is
/// another type, and a composition root that imports both namespaces needs no alias.
/// </para>
/// </remarks>
public sealed class WorkbenchMessageBoxService : IMessageBoxService
{
    /// <summary>
    /// Gets the key of the DarkUI window style (<c>DarkUI.WPF</c> <c>Window.xaml</c>), which a box takes through
    /// <see cref="ModalOptions.WindowStyleKey"/> because an implicit window style never reaches the box's type.
    /// </summary>
    public const string WindowStyleResourceKey = "CustomWindowStyle";

    // The icons of Tomb Editor (TombLib.Icons) replace the system icons of the boxes: the old Windows question mark does not belong on a dark dialog.
    private const string QuestionIcon = "General/severity-question";
    private const string ErrorIcon = "General/severity-error";
    private const string WarningIcon = "General/severity-warning";
    private const string InformationIcon = "General/severity-info";

    // The rest is for the title, the buttons and the borders of the box.
    private const double MaxMessageShareOfScreen = 0.75;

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
            (owner, options) => MessageBoxPresenter.ShowAsync(owner, message, caption, buttons, icon, defaultButton, options),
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
        return ShowCoreAsync((owner, options) => MessageBoxPresenter.ShowAsync(owner, message, caption, buttons, icon, options), cancellationToken);
    }

    /// <inheritdoc />
    public Task<MessageBoxPromptResult> PromptAsync(
        string message,
        string? caption = null,
        MessageBoxPromptOptions? prompt = null,
        MessageBoxIcon icon = MessageBoxIcon.Question,
        CancellationToken cancellationToken = default)
    {
        return ShowCoreAsync((owner, options) => MessageBoxPresenter.PromptAsync(owner, message, caption, icon, prompt, options), cancellationToken);
    }

    // A thread that owns no dispatcher must not get one made for it: Dispatcher.CurrentDispatcher would create a dispatcher that nothing
    // pumps and show the window on that thread.
    private Dispatcher GetDispatcher()
        => _options.Dispatcher
            ?? Application.Current?.Dispatcher
            ?? Dispatcher.FromThread(Thread.CurrentThread)
            ?? throw new InvalidOperationException("A message box needs the dispatcher of the UI thread: create the WPF Application first, or give the service the dispatcher in its options.");

    private async Task<T> ShowCoreAsync<T>(Func<Window?, MessageBoxPresentationOptions, Task<T>> show, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Dispatcher dispatcher = GetDispatcher();

        if (!dispatcher.CheckAccess())
            return await await dispatcher.InvokeAsync(() => ShowCoreAsync(show, cancellationToken));

        DefineInputStyle();

        using var closer = new CancellationCloser(dispatcher, cancellationToken);

        // A shown WPF window as the owner (the registered one, when the callback names none): the box owns itself as that window, which it centers over and closes with.
        Window? owner = _options.GetOwner?.Invoke() ?? DialogOwner.GetWindow();
        T result = await show(owner, CreateOptions(owner, closer));

        if (closer.WasClosedByCancellation)
            throw new OperationCanceledException(cancellationToken);

        return result;
    }

    // The package leaves the text box of a prompt in the look of the platform and asks the host for a style under a key; it is the DarkUI text box style, so the box follows the
    // four palettes, its focus and its selection. The style is written when a box is shown, so it is the one of the palette that is on.
    private static void DefineInputStyle()
    {
        if (Application.Current is { } application && application.TryFindResource(typeof(TextBox)) is Style textBox)
            application.Resources[MessageBoxResourceKeys.MessageBoxContentInputStyle] = new Style(typeof(TextBox), textBox);
    }

    // A box that has no shown WPF owner is owned by the registered window by its handle; with none registered (a zero handle) it has no native owner, and the modal finds a window of the application.
    private static NativeWindow? GetNativeOwner(Window? owner)
        => owner is null ? DialogOwner.NativeOwnerOf(DialogOwner.Handle) : null;

    private MessageBoxPresentationOptions CreateOptions(Window? owner, CancellationCloser closer)
        => MessageBoxPresenter.DefaultOptions with
        {
            Labels = Labels,

            Modal = ModalOptions.Default with
            {
                // A box that a token closes must be a window: the overlay lives inside the owner window, which the closer must never close.
                Presentation = closer.IsCancelable ? ModalPresentationMode.Window : _options.Presentation,

                NativeOwner = GetNativeOwner(owner),
                WindowStyleKey = Application.Current?.TryFindResource(WindowStyleResourceKey) is Style ? WindowStyleResourceKey : null
            },

            QuestionIconOverride = IconSources.Load(QuestionIcon),
            ErrorIconOverride = IconSources.Load(ErrorIcon),
            WarningIconOverride = IconSources.Load(WarningIcon),
            InformationIconOverride = IconSources.Load(InformationIcon),
            ConfigureContent = content =>
            {
                ScrollTallMessage(content);
                closer.Attach(content);
            }
        };

    // The box grows with its message, so one that is taller than the screen would leave the buttons outside it: such a message scrolls, and every other one shows as the package draws it.
    private static void ScrollTallMessage(MessageBoxContent content)
    {
        if (content.Message is not string message)
            return;

        double maxHeight = SystemParameters.WorkArea.Height * MaxMessageShareOfScreen;
        var text = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, MaxWidth = content.MaxTextWidth };

        text.SetBinding(TextBlock.ForegroundProperty, new Binding(nameof(content.Foreground)) { Source = content });
        text.Measure(new Size(content.MaxTextWidth, double.PositiveInfinity));

        if (text.DesiredSize.Height > maxHeight)
            content.Message = new ScrollViewer { Content = text, MaxHeight = maxHeight, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    // Closes the box window when the token is canceled. The window is known once the content loaded into it.
    private sealed class CancellationCloser : IDisposable
    {
        private readonly Dispatcher _dispatcher;
        private readonly CancellationTokenRegistration _registration;

        private Window? _window;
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
                _window = Window.GetWindow(content);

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
