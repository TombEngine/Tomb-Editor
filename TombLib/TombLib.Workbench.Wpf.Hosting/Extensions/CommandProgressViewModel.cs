using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using TombLib.Extensions;
using TombLib.WPF.Dialogs;

namespace TombLib.Workbench.Wpf.Extensions;

/// <summary>
/// Shows how far a command of an extension is.
/// </summary>
public sealed partial class CommandProgressViewModel : DialogViewModel
{
    [ObservableProperty]
    private string _text = string.Empty;

    [ObservableProperty]
    private double _share;

    [ObservableProperty]
    private bool _isShareUnknown = true;

    /// <summary>Initializes a new instance of the <see cref="CommandProgressViewModel"/> class.</summary>
    /// <param name="title">The title of the command.</param>
    public CommandProgressViewModel(string title)
        => Title = title;

    /// <summary>
    /// Shows a report.
    /// </summary>
    /// <param name="progress">The report.</param>
    public void Show(CommandProgress progress)
    {
        Text = progress.Text;
        IsShareUnknown = progress.Share is not { } share || double.IsNaN(share);
        Share = IsShareUnknown ? 0.0 : Math.Clamp(progress.Share!.Value, 0.0, 1.0);
    }

    [RelayCommand]
    private void Cancel()
        => RequestClose(false);
}
