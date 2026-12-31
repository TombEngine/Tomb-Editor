using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using TombLib.Extensions;
using TombLib.Extensions.Hosting;
using TombLib.Extensions.Wpf;
using TombLib.Workbench.Threading;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services.Abstract;

namespace TombLib.Workbench.Wpf.Extensions.Panels;

/// <summary>
/// Opens the windows of all extensions with the dialogs of the program.
/// </summary>
/// <param name="program">Closes the windows when the program ends.</param>
/// <param name="contents">Makes the places of the contents.</param>
/// <param name="questions">Knows whose turn it is to ask the user.</param>
/// <param name="windows">Knows whether a window of the program waits for the user.</param>
/// <param name="getDialogs">Gets what shows the windows. It is asked when there is one to show, so a program without windows can have the service too.</param>
/// <param name="places">Keeps the places of the windows.</param>
/// <param name="text">The language of the user.</param>
/// <param name="dispatcher">The dispatcher of the UI thread, or <see langword="null"/> when the program has none.</param>
public sealed class ExtensionWindows(
    IProgram program, ExtensionContents contents, ExtensionQuestions questions, IQuestionWindows windows, Func<DialogHost> getDialogs, ExtensionWindowPlaces places, ILocalizationService text, IUiDispatcher? dispatcher = null)
{
    // The windows beside the main window, by their key.
    private readonly Dictionary<string, ExtensionWindowViewModel> _open = new(StringComparer.OrdinalIgnoreCase);

    private Window? _mainWindow;

    // A window without an owner of its own would belong to the one that is in front, such as a panel, and close with it. A window without a handle owns no other one.
    private Window? Owner => _mainWindow is { IsLoaded: true } ? _mainWindow : null;

    /// <summary>
    /// Opens the windows over the main window from now on.
    /// </summary>
    /// <param name="mainWindow">The main window.</param>
    public void Attach(Window mainWindow)
        => _mainWindow = mainWindow;

    /// <summary>
    /// Gets the service that an extension names in its constructor.
    /// </summary>
    /// <param name="extension">The extension.</param>
    /// <returns>The windows of the extension.</returns>
    public IExtensionWindows For(ExtensionManifest extension)
        => new OfExtension(this, extension);

    private static void Check(ExtensionWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(window.Create);
        ArgumentException.ThrowIfNullOrWhiteSpace(window.Title);
        ContentRules.CheckName(window.Name);

        if (window.Size is { } size)
            ContentRules.CheckSize(size);
    }

    private static string GetKey(ExtensionManifest extension, ExtensionWindow window)
        => $"window:{extension.Id}/{window.Name}";

    private static ShowOutcome Refuse(RefusalKind kind, string? reason = null)
        => new(OutcomeKind.Refused) { Reason = reason, Refusal = kind };

    private async Task<ShowOutcome> ShowAsync(ExtensionManifest extension, ExtensionWindow window, CancellationToken cancellationToken)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, program.CancellationToken);

        return await dispatcher.RunOnUiThreadAsync(() => Show(extension, window), cancellation.Token).ConfigureAwait(false);
    }

    private ShowOutcome Show(ExtensionManifest extension, ExtensionWindow window)
    {
        if (windows.GetBusyReason(null) is { } reason)
            return Refuse(RefusalKind.Busy, reason);

        string key = GetKey(extension, window);

        _open.GetValueOrDefault(key)?.EndIfClosed();

        if (_open.TryGetValue(key, out ExtensionWindowViewModel? open))
        {
            _ = getDialogs().ActivateTool(open);
            return new ShowOutcome(OutcomeKind.Unchanged);
        }

        if (Create(extension, window, () => _open.Remove(key)) is not { } created)
            return Refuse(RefusalKind.Failed, text.Format("~TombLib.Extensions.ContentFailed", extension.Name));

        _open.Add(key, created);

        try
        {
            getDialogs().ShowTool(created, Owner, placement: GetPlacement(extension, window));
        }
        catch
        {
            created.OnClosed();
            throw;
        }

        return new ShowOutcome(OutcomeKind.Done);
    }

    private Task<ShowOutcome> ShowDialogAsync(ExtensionManifest extension, ExtensionWindow window, CancellationToken cancellationToken)
        => questions.ShowInTurnAsync(extension, (owner, token) => Task.FromResult(ShowDialog(extension, window, owner as Window, token)), static (kind, reason) => Refuse(kind, reason), cancellationToken);

    private ShowOutcome ShowDialog(ExtensionManifest extension, ExtensionWindow window, Window? owner, CancellationToken cancellationToken)
    {
        if (Create(extension, window, static () => { }) is not { } created)
            return Refuse(RefusalKind.Failed, text.Format("~TombLib.Extensions.ContentFailed", extension.Name));

        Action? leave = null;
        bool isAccepted;

        created.Opened += (_, _) =>
        {
            object? before = questions.SetOwnWindow(extension, Window.GetWindow(created.Content));

            leave = () => questions.SetOwnWindow(extension, before);
        };

        using (cancellationToken.Register(() => Post(() => created.Close(isAccepted: false))))
        {
            try
            {
                isAccepted = getDialogs().ShowModal(created, owner is { IsVisible: true } ? owner : Owner, GetPlacement(extension, window));
            }
            finally
            {
                leave?.Invoke();
            }
        }

        cancellationToken.ThrowIfCancellationRequested();

        return isAccepted ? new ShowOutcome(OutcomeKind.Done) : Refuse(RefusalKind.Declined);
    }

    // The content comes first: a window that has nothing to show does not open.
    private ExtensionWindowViewModel? Create(ExtensionManifest extension, ExtensionWindow window, Action closed)
    {
        ExtensionWindowViewModel? created = null;
        ExtensionContent content = contents.Add(extension, token => window.Create(new OpenWindow(isAccepted => Post(() => created?.Close(isAccepted)), token)));

        created = new ExtensionWindowViewModel(
            window.Title, content,
            _ =>
            {
                closed();
                content.End();
            },
            () => CanClose(extension, window)) { Size = window.Size, CanResize = window.CanResize };

        if (content.Make())
            return created;

        content.End();

        return null;
    }

    // The window must not stay open for ever because the question about it fails.
    private bool CanClose(ExtensionManifest extension, ExtensionWindow window)
    {
        try
        {
            return window.CanClose?.Invoke() != false;
        }
        catch (Exception exception)
        {
            _ = contents.Report(extension, $"The extension {extension.Name} failed when a window was closed.", exception);

            return true;
        }
    }

    private DialogPlacement? GetPlacement(ExtensionManifest extension, ExtensionWindow window)
        => window.Size is null ? null : new DialogPlacement(places, GetKey(extension, window));

    private void Post(Action action)
    {
        if (dispatcher is null)
            action();
        else
            dispatcher.Post(action);
    }

    private sealed class OfExtension(ExtensionWindows all, ExtensionManifest extension) : IExtensionWindows
    {
        public Task<ShowOutcome> ShowAsync(ExtensionWindow window, CancellationToken cancellationToken = default)
        {
            Check(window);

            return all.ShowAsync(extension, window, cancellationToken);
        }

        public Task<ShowOutcome> ShowDialogAsync(ExtensionWindow window, CancellationToken cancellationToken = default)
        {
            Check(window);

            return all.ShowDialogAsync(extension, window, cancellationToken);
        }
    }
}
