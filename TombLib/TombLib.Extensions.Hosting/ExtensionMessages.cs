namespace TombLib.Extensions.Hosting;

/// <summary>
/// Shows the messages of one extension, with its name before the text, so the user knows who says it.
/// </summary>
/// <param name="messages">Shows messages to the user.</param>
/// <param name="name">The name of the extension.</param>
internal sealed class ExtensionMessages(IExtensionMessages messages, string name) : IExtensionMessages
{
    /// <inheritdoc />
    public void Show(string text, MessageKind kind = MessageKind.Information)
        => messages.Show($"{name}: {text}", kind);
}
