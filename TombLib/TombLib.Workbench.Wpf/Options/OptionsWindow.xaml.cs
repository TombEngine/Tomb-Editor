using System;
using System.Windows;

namespace TombLib.Workbench.Wpf.Options;

/// <summary>
/// The Options window of the workbench (plan T16): the pages and the controls come from the settings the model describes, in the look of the options window of Tomb Editor.
/// </summary>
public partial class OptionsWindow : Window
{
    private readonly Action<Size>? _saveSize;

    /// <summary>
    /// Initializes a new instance of the <see cref="OptionsWindow"/> class.
    /// </summary>
    /// <param name="model">The model of the window.</param>
    /// <param name="savedSize">The size the user left the window at last time, or <see langword="null"/> for the default.</param>
    /// <param name="saveSize">Remembers the size when the window closes, or <see langword="null"/> to remember nothing.</param>
    public OptionsWindow(OptionsViewModel model, Size? savedSize = null, Action<Size>? saveSize = null)
    {
        ArgumentNullException.ThrowIfNull(model);

        _saveSize = saveSize;

        InitializeComponent();

        DataContext = model;

        if (savedSize is { Width: >= 560.0, Height: >= 420.0 } size)
        {
            Width = Math.Min(size.Width, SystemParameters.WorkArea.Width);
            Height = Math.Min(size.Height, SystemParameters.WorkArea.Height);
        }

        model.CloseRequested += HandleCloseRequested;
        Closing += HandleClosing;
        Loaded += (_, _) => SearchBox.Focus();
    }

    private void HandleCloseRequested(object? sender, EventArgs e)
        => Close();

    // A window that is closed by its own button or the system menu without OK drops the drafts, as Cancel does.
    private void HandleClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _saveSize?.Invoke(new Size(ActualWidth, ActualHeight));

        if (DataContext is OptionsViewModel model)
        {
            model.CloseRequested -= HandleCloseRequested;
            model.DiscardDrafts();
        }
    }
}
