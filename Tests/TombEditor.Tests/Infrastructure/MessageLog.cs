using System.Collections;

namespace TombEditor.Tests.Infrastructure;

/// <summary>
/// The messages that the views heard since the log was made (<see cref="Workspace.Hear"/>), in their order. Some of them come from background tasks, so the log can be read while it is written.
/// </summary>
internal sealed class MessageLog : IEnumerable<object>
{
    private readonly List<object> _messages = [];

    /// <summary>Starts a log.</summary>
    /// <param name="workspace">The workspace whose messages it takes.</param>
    public MessageLog(Workspace workspace)
        => workspace.Hear(message =>
        {
            lock (_messages)
                _messages.Add(message);
        });

    /// <summary>Forgets what was heard.</summary>
    public void Clear()
    {
        lock (_messages)
            _messages.Clear();
    }

    public IEnumerator<object> GetEnumerator()
    {
        lock (_messages)
            return ((IEnumerable<object>)[.. _messages]).GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
        => GetEnumerator();
}
