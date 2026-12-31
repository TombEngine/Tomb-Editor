#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DarkUI.WPF;
using NLog;
using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using TombLib;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Workbench.Commands;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;

namespace TombEditor.Features.Dialogs.Operation;

/// <summary>Lifecycle of the running operation; the View mirrors it onto the taskbar button.</summary>
public enum OperationState
{
    Running,
    Succeeded,
    Cancelled,
    Failed
}

public partial class OperationDialogWindowViewModel : DialogViewModel, IProgressReporter
{
    public sealed class LogEntry
    {
        public string Text { get; init; } = string.Empty;

        // The view draws the full-width row in the status color of the severity, so warnings and errors
        // read as solid colored rows rather than partial-width "striped" highlights.
        public StatusSeverity Severity { get; init; } = StatusSeverity.None;
    }

    private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

    private readonly Action<IProgressReporter, CancellationToken> _operation;
    private readonly bool _autoCloseWhenDone;

    // For a caller that gets the reason and shows it in its own way.
    private readonly bool _closesWhenFailed;
    private readonly CancellationTokenSource _cts = new();
    private readonly Dispatcher _dispatcher;
    private readonly ILocalizationService _localizationService;

    // Ends the operation and closes the window, without the user.
    private readonly CancellationToken _cancellationToken;

    private Task? _task;
    private string? _failure;
    private IntPtr _hwnd = IntPtr.Zero;

    [ObservableProperty] private bool _isProgressVisible = true;
    [ObservableProperty] private int _progress;
    [ObservableProperty] private OperationState _state = OperationState.Running;
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(OkCommand))] private bool _isOkEnabled;
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(CancelCommand))] private bool _isCancelEnabled = true;
    [ObservableProperty] private StatusSeverity _logSeverity = StatusSeverity.None;

    public ObservableCollection<LogEntry> LogEntries { get; } = new();

    public OperationDialogWindowViewModel(
        string operationName,
        bool autoCloseWhenDone,
        bool noProgressBar,
        Action<IProgressReporter, CancellationToken> operation,
        ILocalizationService? localizationService = null,
        CancellationToken cancellationToken = default,
        bool closesWhenFailed = false)
    {
        _cancellationToken = cancellationToken;
        Title = operationName;
        _autoCloseWhenDone = autoCloseWhenDone;
        _closesWhenFailed = closesWhenFailed;
        IsProgressVisible = !noProgressBar;
        _operation = operation;
        _localizationService = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);
        _dispatcher = Dispatcher.CurrentDispatcher;
    }

    /// <summary>Provided by the View on Loaded; owns sub-dialogs raised during the operation.</summary>
    public void SetWindowHandle(IntPtr hwnd) => _hwnd = hwnd;

    /// <summary>Gets how the operation ended, once the window is closed.</summary>
    /// <returns>The end, with the message of the error when it failed.</returns>
    public CommandEnd GetEnd()
        => DialogResult == true ? CommandEnd.Done : _failure is { } failure ? CommandEnd.Failed(failure) : CommandEnd.Cancelled;

    public async void Start()
    {
        using CancellationTokenRegistration cancellation = _cancellationToken.Register(() => _dispatcher.BeginInvoke(EndThread));

        try
        {
            IsCancelEnabled = true;
            IsOkEnabled = false;

            _task = Task.Run(() =>
            {
                _operation(this, _cts.Token);
                _cts.Token.ThrowIfCancellationRequested();
            });

            await _task;
            OnSuccess();
        }
        catch (Exception ex)
        {
            OnFailure(ex);
            _logger.Error(ex, "Operation failed: " + Title);

            string message = _localizationService.Format("ErrorMessage", ex.Message);
            if (ex.InnerException is not null)
                message += " : " + ex.InnerException.Message;

            AppendLine(message, StatusSeverity.Error);
            if (_closesWhenFailed || (State is OperationState.Cancelled && _cancellationToken.IsCancellationRequested))
            {
                RequestClose(false);
                return;
            }
#if DEBUG
            throw;
#endif
        }
    }

    private void OnFailure(Exception ex)
    {
        // State first: the View stops mirroring Progress onto the taskbar once the operation
        // has ended, so the red error bar keeps its last value.
        State = ex is not OperationCanceledException ? OperationState.Failed : OperationState.Cancelled;

        _failure = State is OperationState.Failed ? ex.Message : null;
        Progress = 0;
        IsCancelEnabled = true;
        IsOkEnabled = false;
        LogSeverity = StatusSeverity.Error;
    }

    private void OnSuccess()
    {
        State = OperationState.Succeeded;

        Progress = 100;
        IsOkEnabled = true;
        IsCancelEnabled = false;
        LogSeverity = StatusSeverity.Success;

        if (_autoCloseWhenDone)
            RequestClose(true);
    }

    private void AddMessage(float? progress, string message, bool isWarning)
    {
        if (_cts.IsCancellationRequested)
            return;

        _dispatcher.BeginInvoke(() =>
        {
            if (progress.HasValue)
                Progress = (int)Math.Round(MathC.Clamp(progress.Value, 0, 100), 0);

            if (!string.IsNullOrEmpty(message))
                AppendLine(message, isWarning ? StatusSeverity.Warning : StatusSeverity.None);
        });
    }

    private void AppendLine(string message, StatusSeverity severity)
        => LogEntries.Add(new LogEntry { Text = message, Severity = severity });

    void IProgressReporter.ReportWarn(string message)
    {
        _logger.Warn(message);
        AddMessage(null, message, true);
    }

    void IProgressReporter.ReportInfo(string message)
    {
        _logger.Info(message);
        AddMessage(null, message, false);
    }

    void IProgressReporter.ReportProgress(float progress, string message)
    {
        _logger.Info(progress + " - " + message);
        AddMessage(progress, message, false);
    }

    void IDialogHandler.RaiseDialog(IDialogDescription description)
    {
        // GraphicalDialogHandler needs an IWindowOwner owner. Wrap the WPF HWND.
        var owner = _hwnd != IntPtr.Zero ? (IWindowOwner)new HwndOwner(_hwnd) : null!;
        GraphicalDialogHandler.HandleDialog(description, owner);
    }

    [RelayCommand(CanExecute = nameof(IsOkEnabled))]
    private void Ok() => RequestClose(true);

    [RelayCommand(CanExecute = nameof(IsCancelEnabled))]
    private void Cancel()
    {
        if (_task is not null && _task.Status >= TaskStatus.RanToCompletion)
        {
            RequestClose(false);
            return;
        }
        EndThread();
    }

    private void EndThread()
    {
        if (State is not OperationState.Running || _cts.IsCancellationRequested)
            return;

        _cts.Cancel();
        AppendLine(_localizationService["StoppingProcess"], StatusSeverity.Error);
    }

    /// <summary>Asks to end the operation when the user closes the window while it runs, which keeps the window open until it has stopped.</summary>
    public override bool CanClose()
    {
        if (_task is null)
            return true;

        if (_task.Status <= TaskStatus.Running)
        {
            if (!_cts.IsCancellationRequested)
                EndThread();
            return false;
        }

        return true;
    }

    private sealed class HwndOwner : IWindowOwner
    {
        public HwndOwner(IntPtr h) { Handle = h; }
        public IntPtr Handle { get; }
    }
}
