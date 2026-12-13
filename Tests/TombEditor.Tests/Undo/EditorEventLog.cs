using System.Collections;

namespace TombEditor.Tests.Undo;

/// <summary>
/// Collects editor events. The editor raises some of them from background tasks, so the log can be read while it is written.
/// </summary>
internal sealed class EditorEventLog : IEnumerable<IEditorEvent>
{
    private readonly List<IEditorEvent> _events = [];

    public void Add(IEditorEvent editorEvent)
    {
        lock (_events)
            _events.Add(editorEvent);
    }

    public void Clear()
    {
        lock (_events)
            _events.Clear();
    }

    public IEnumerator<IEditorEvent> GetEnumerator()
    {
        lock (_events)
            return ((IEnumerable<IEditorEvent>)[.. _events]).GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
