using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using DarkUI.WPF;
using Nickelony.Toolkit.MessageBox;
using Nickelony.Toolkit.MessageBox.Wpf;
using TombLib.Workbench.Dialogs;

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
/// A call from another thread is marshalled to the UI thread. A WPF box is a modal window, so the call returns when the user has
/// answered, and the UI thread keeps pumping while it waits (this is not a block on a task). The service holds no state apart from
/// <see cref="Labels"/>, which the studio assigns again after a language switch.
/// </para>
/// </remarks>
public sealed class MessageBoxService : IMessageBoxService
{
    /// <summary>
    /// Gets the key of the DarkUI window style (<c>DarkUI.WPF</c> <c>Window.xaml</c>), which a box takes through
    /// <see cref="MessageBoxWindowOptions.WindowStyleOverrideKey"/> because an implicit window style never reaches the box's type.
    /// </summary>
    public const string WindowStyleKey = "CustomWindowStyle";

    private readonly MessageBoxServiceOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="MessageBoxService"/> class.
    /// </summary>
    /// <param name="options">The owner, labels and presentation, or <see langword="null"/> for the defaults.</param>
    public MessageBoxService(MessageBoxServiceOptions? options = null)
    {
        _options = options ?? new MessageBoxServiceOptions();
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
        ArgumentNullException.ThrowIfNull(message);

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
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(buttons);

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
        ArgumentNullException.ThrowIfNull(message);

        return ShowCoreAsync((owner, options) => MessageBoxWindow.PromptAsync(owner, message, caption, icon, prompt, options), cancellationToken);
    }

    private static Dispatcher GetDispatcher()
        => Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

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

    private MessageBoxWindowOptions CreateOptions(Window? owner, CancellationCloser closer)
        => MessageBoxWindow.DefaultOptions with
        {
            Labels = Labels,

            // A box that a token closes must be a window: the overlay lives inside the owner window, which the closer must never close.
            Presentation = closer.IsCancelable ? MessageBoxPresentationMode.Window : _options.Presentation,

            OwnerHandle = owner is null ? _options.GetOwnerHandle?.Invoke() ?? 0 : 0,
            WindowStyleOverrideKey = Application.Current?.TryFindResource(WindowStyleKey) is Style ? WindowStyleKey : null,
            ConfigureContent = closer.Attach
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
