using System;
using System.Threading;
using System.Threading.Tasks;
using Nickelony.Toolkit.MessageBox;

namespace TombLib.Workbench.Dialogs;

/// <summary>
/// The questions that most callers ask, over <see cref="IMessageBoxService.ShowAsync(string, string?, MessageBoxButtons, MessageBoxIcon, MessageBoxDefaultButton, CancellationToken)"/>.
/// </summary>
public static class MessageBoxServiceExtensions
{
    /// <summary>Shows a notice with an OK button and the information icon.</summary>
    /// <param name="service">The service.</param>
    /// <param name="message">The notice.</param>
    /// <param name="caption">The title of the box.</param>
    /// <param name="cancellationToken">Closes the box when canceled.</param>
    /// <returns>A task that completes when the user closed the box.</returns>
    public static Task ShowInformationAsync(this IMessageBoxService service, string message, string? caption = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(service);

        return service.ShowAsync(message, caption, MessageBoxButtons.OK, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1, cancellationToken);
    }

    /// <summary>Shows a notice with an OK button and the warning icon.</summary>
    /// <param name="service">The service.</param>
    /// <param name="message">The notice.</param>
    /// <param name="caption">The title of the box.</param>
    /// <param name="cancellationToken">Closes the box when canceled.</param>
    /// <returns>A task that completes when the user closed the box.</returns>
    public static Task ShowWarningAsync(this IMessageBoxService service, string message, string? caption = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(service);

        return service.ShowAsync(message, caption, MessageBoxButtons.OK, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1, cancellationToken);
    }

    /// <summary>Shows a notice with an OK button and the error icon.</summary>
    /// <param name="service">The service.</param>
    /// <param name="message">The notice.</param>
    /// <param name="caption">The title of the box.</param>
    /// <param name="cancellationToken">Closes the box when canceled.</param>
    /// <returns>A task that completes when the user closed the box.</returns>
    public static Task ShowErrorAsync(this IMessageBoxService service, string message, string? caption = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(service);

        return service.ShowAsync(message, caption, MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, cancellationToken);
    }

    /// <summary>Asks a yes or no question.</summary>
    /// <param name="service">The service.</param>
    /// <param name="message">The question.</param>
    /// <param name="caption">The title of the box.</param>
    /// <param name="isRisky">Whether the action cannot be undone, which shows the warning icon and makes No the default button.</param>
    /// <param name="cancellationToken">Closes the box when canceled.</param>
    /// <returns><see langword="true"/> when the user answered Yes. Closing the box answers No.</returns>
    public static async Task<bool> ConfirmAsync(this IMessageBoxService service, string message, string? caption = null, bool isRisky = false, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(service);

        MessageBoxOutcome outcome = await service.ShowAsync(
            message,
            caption,
            MessageBoxButtons.YesNo,
            isRisky ? MessageBoxIcon.Warning : MessageBoxIcon.Question,
            isRisky ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1,
            cancellationToken);

        return outcome == MessageBoxOutcome.Yes;
    }
}
