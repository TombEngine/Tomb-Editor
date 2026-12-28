#nullable enable

using Nickelony.Toolkit.AsyncCoordination.Threading;
using System;
using TombLib.Extensions;
using TombLib.Utils;
using TombLib.Workbench.Threading;

namespace SoundTool.ExtensionHosting;

/// <summary>
/// Gives the messages of the extensions to the main window, which shows them as popups.
/// </summary>
/// <param name="dispatcher">Brings a message from another thread to the UI thread, or <see langword="null"/> to stay on the thread of the caller.</param>
public sealed class SoundToolExtensionMessages(IUiDispatcher? dispatcher = null) : IExtensionMessages
{
    /// <summary>Raised on the UI thread for each message. A message that comes before the window listens is not shown.</summary>
    public event Action<string, PopupType>? Shown;

    /// <inheritdoc />
    public void Show(string text, MessageKind kind = MessageKind.Information)
        => dispatcher.RunOnUiThread(() => Shown?.Invoke(text, GetPopup(kind)));

    private static PopupType GetPopup(MessageKind kind) => kind switch
    {
        MessageKind.Warning => PopupType.Warning,
        MessageKind.Error => PopupType.Error,
        _ => PopupType.Info
    };
}
