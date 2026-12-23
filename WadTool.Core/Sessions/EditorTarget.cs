using TombLib.Wad;
using WadTool.Documents;

namespace WadTool.Sessions;

/// <summary>
/// What an editor session works on: always a wad session, and within it an object, the whole wad, or the mesh that a parent editor gives. The target carries the state of the wad that
/// the editor writes to (its document state), filled from the wad session when the target is made, so no service of the editor session resolves a service of the wad session.
/// </summary>
public abstract record EditorTarget
{
    /// <summary>Initializes a new instance of the <see cref="EditorTarget"/> class.</summary>
    /// <param name="session">The wad session that the editor works on.</param>
    /// <param name="document">The document state of that wad session.</param>
    private protected EditorTarget(WadSession session, WadDocumentState document)
    {
        Session = session;
        Document = document;
    }

    /// <summary>Gets the wad session that the editor works on.</summary>
    public WadSession Session { get; }

    /// <summary>Gets the wad that the editor reads and commits to.</summary>
    public Wad2 Wad => Session.Wad;

    /// <summary>Gets the document state of the wad, which the editor marks unsaved when it commits.</summary>
    public WadDocumentState Document { get; }
}

/// <summary>An object of a wad: the animation, skeleton, static and sprite sequence editors work on one.</summary>
public sealed record WadObjectTarget : EditorTarget
{
    /// <summary>Initializes a new instance of the <see cref="WadObjectTarget"/> class.</summary>
    /// <param name="session">The wad session that holds the object.</param>
    /// <param name="id">The id of the object.</param>
    /// <exception cref="System.ObjectDisposedException">The wad session ended.</exception>
    public WadObjectTarget(WadSession session, IWadObjectId id)
        : base(session, WadDocumentState.Of(session))
        => Id = id;

    /// <summary>Gets the id of the object.</summary>
    public IWadObjectId Id { get; }
}

/// <summary>A whole wad: the mesh editor in its tree mode works on every mesh of one.</summary>
public sealed record WadTarget : EditorTarget
{
    /// <summary>Initializes a new instance of the <see cref="WadTarget"/> class.</summary>
    /// <param name="session">The wad session.</param>
    /// <exception cref="System.ObjectDisposedException">The wad session ended.</exception>
    public WadTarget(WadSession session)
        : base(session, WadDocumentState.Of(session))
    { }
}

/// <summary>
/// What a parent editor gives: the mesh editor that a static or skeleton editor opens works on a mesh of its parent and returns it. It works on the wad session of its parent.
/// </summary>
public sealed record ParentEditorTarget : EditorTarget
{
    /// <summary>Initializes a new instance of the <see cref="ParentEditorTarget"/> class.</summary>
    /// <param name="parent">The editor session that opens the nested editor.</param>
    public ParentEditorTarget(EditorSession parent)
        : base(parent.Target.Session, parent.Target.Document)
        => Parent = parent;

    /// <summary>Gets the editor session that opened the nested editor; when it ends, the nested session ends first.</summary>
    public EditorSession Parent { get; }
}
