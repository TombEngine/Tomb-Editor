using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.Extensions;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>The row of a button, which shows beside it that the work goes on and what came of it. It has no value.</summary>
/// <param name="option">The button.</param>
public sealed partial class ButtonOptionRow(ButtonOption option) : ExtensionOptionRow(option)
{
    private Func<CancellationToken, Task<ButtonAnswer?>>? _run;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDone), nameof(IsFailed), nameof(HasFailed))]
    private ButtonAnswer? _answer;

    /// <summary>Gets a value indicating whether the last press ended well and says nothing itself.</summary>
    public bool IsDone => Answer is { Text: null or "", HasFailed: false };

    /// <summary>Gets a value indicating whether the last press failed and says nothing itself.</summary>
    public bool IsFailed => Answer is { Text: null or "", HasFailed: true };

    /// <summary>Gets a value indicating whether the last press failed.</summary>
    public bool HasFailed => Answer is { HasFailed: true };

    /// <inheritdoc />
    /// <remarks>An empty text, which cannot be changed.</remarks>
    public override object Value
    {
        get => string.Empty;
        set { }
    }

    /// <summary>
    /// Gives the button what it needs to run.
    /// </summary>
    /// <param name="rows">All rows of the extension, whose values the button can read.</param>
    /// <param name="run">Runs it with the values.</param>
    internal void Connect(IReadOnlyList<ExtensionOptionRow> rows, Func<ButtonOption, IReadOnlyDictionary<string, object>, CancellationToken, Task<ButtonAnswer?>> run)
        => _run = cancellationToken => run(option, rows.Where(static row => row is not ButtonOptionRow).ToDictionary(static row => row.Option.Name, static row => row.Value), cancellationToken);

    /// <summary>
    /// Shows the work of the button when it goes on since an earlier page of the options, as if it had been pressed here.
    /// </summary>
    /// <param name="isRunning">Tells whether the work of a button goes on.</param>
    internal void Join(Func<ButtonOption, bool> isRunning)
    {
        if (!RunCommand.IsRunning && isRunning(option))
            RunCommand.Execute(null);
    }

    [RelayCommand(IncludeCancelCommand = true)]
    private async Task RunAsync(CancellationToken cancellationToken)
    {
        Answer = null;

        if (_run is not null)
            Answer = await _run(cancellationToken);
    }
}
