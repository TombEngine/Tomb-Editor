namespace TombLib.Extensions;

/// <summary>
/// Tells the user something in passing, as a short message that goes away by itself.
/// Only the program implements it, and a later version can add members.
/// </summary>
public interface IExtensionMessages
{
    /// <summary>
    /// Shows a message, in place of the one that is shown. It can be called on any thread.
    /// </summary>
    /// <param name="text">The text. The program puts the name of the extension before it.</param>
    /// <param name="kind">The kind of the message, which gives it its color where the program has one for it.</param>
    void Show(string text, MessageKind kind = MessageKind.Information);
}

/// <summary>
/// The kind of a message to the user. A later version can add some.
/// </summary>
public enum MessageKind
{
    /// <summary>Something that the user wants to know.</summary>
    Information,

    /// <summary>Something that the user should look at.</summary>
    Warning,

    /// <summary>Something that did not work.</summary>
    Error
}
