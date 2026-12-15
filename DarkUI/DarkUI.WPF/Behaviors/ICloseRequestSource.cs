using System;

namespace DarkUI.WPF.Behaviors;

/// <summary>
/// What a view model implements to ask its window to close (<see cref="CloseOnRequestBehavior"/> does it): the OK and Cancel of a dialog that close it after they did their work.
/// </summary>
public interface ICloseRequestSource
{
    /// <summary>Raised when the view model asks the window that shows it to close.</summary>
    event EventHandler? CloseRequested;
}
