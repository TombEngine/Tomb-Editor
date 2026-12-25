#nullable enable

using CommunityToolkit.Mvvm.Messaging;

namespace TombEditor.Events;

/// <summary>How one type of message becomes an event of the editor.</summary>
internal interface IEditorEventTranslation
{
    /// <summary>Lets a subscriber hear the messages of the type.</summary>
    /// <param name="messenger">The messenger of the editor.</param>
    /// <param name="subscriber">The subscriber.</param>
    void Register(IMessenger messenger, EditorEventSubscriptions.Subscriber subscriber);
}
