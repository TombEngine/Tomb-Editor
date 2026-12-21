#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using System;
using TombLib.Services;
using TombLib.Wad;
using TombLib.WPF.Dialogs;
using WadTool.Features.Dialogs.AnimEditor;
using WadTool.Features.Dialogs.MeshEditor;
using WadTool.Features.Dialogs.SkeletonEditor;
using WadTool.Features.Dialogs.SpriteSequenceEditor;
using WadTool.Features.Dialogs.StaticEditor;
using WadTool.Services;
using WadTool.Sessions;

namespace WadTool.Features.Dialogs;

/// <summary>
/// The launcher of the item editors over the dialog host: it finds the target of an editor (the main selection in the destination, the destination itself or a parent editor),
/// opens the editor session on the wad session of the target, shows the modal window and ends the session when the window closed.
/// </summary>
/// <remarks>
/// An editor commits into the wad itself: the static, skeleton and sprite sequence editors and the animation editor mark the wad unsaved when they are accepted, and the launcher
/// then reports the change of the wad, after the editor session ended. The mesh editor reports its changes itself, because it edits the meshes of the wad in place.
/// </remarks>
public sealed class EditorLauncher : IEditorLauncher
{
    private readonly IWadWorkspace _workspace;
    private readonly WadToolClass _tool;
    private readonly Configuration _configuration;
    private readonly IReferenceLevelService _referenceLevel;
    private readonly IMessenger _messenger;
    private readonly IWadToolDialogs _dialogs;
    private readonly DialogHost _host;

    /// <summary>Initializes a new instance of the <see cref="EditorLauncher"/> class.</summary>
    /// <param name="workspace">The open wads and the main selection, which name the target of an editor.</param>
    /// <param name="tool">The tool object, which the mesh file prompts of the editors still read the destination through.</param>
    /// <param name="configuration">The configuration, which the editors read and write.</param>
    /// <param name="referenceLevel">The reference level, whose sounds the editors play.</param>
    /// <param name="messenger">The messenger of the program, on which the animation editor follows the reference level.</param>
    /// <param name="dialogs">The dialogs of the main window, whose owner owns the editors that the main window opens.</param>
    /// <param name="host">The dialog host, which shows the windows of the editors.</param>
    public EditorLauncher(
        IWadWorkspace workspace,
        WadToolClass tool,
        Configuration configuration,
        IReferenceLevelService referenceLevel,
        IMessenger messenger,
        IWadToolDialogs dialogs,
        DialogHost host)
    {
        _workspace = workspace;
        _tool = tool;
        _configuration = configuration;
        _referenceLevel = referenceLevel;
        _messenger = messenger;
        _dialogs = dialogs;
        _host = host;
    }

    /// <inheritdoc/>
    public void EditObject()
    {
        if (_workspace.MainSelection is not { WadArea: WadArea.Destination } selection || _workspace.Destination is not { } session || session.Wad.TryGet(selection.Id) is not { } wadObject)
            return;

        var target = new WadObjectTarget(session, wadObject.Id);

        switch (wadObject)
        {
            case WadStatic staticMesh:
                Edit(target, editor => Show(new StaticEditorWindowViewModel(editor, _tool, _configuration, _referenceLevel, this, staticMesh), _dialogs.Owner));
                break;

            case WadMoveable:
                Edit(target, editor => Show(new AnimationEditorWindowViewModel(editor, _configuration, _referenceLevel, _messenger), _dialogs.Owner));
                break;

            case WadSpriteSequence spriteSequence:
                Edit(target, _ => Show(new SpriteSequenceEditorWindowViewModel(target, spriteSequence), _dialogs.Owner));
                break;
        }
    }

    /// <inheritdoc/>
    public void EditSkeleton()
    {
        if (_workspace.MainSelection is not { WadArea: WadArea.Destination, Id: WadMoveableId moveableId } || _workspace.Destination is not { } session)
            return;

        Edit(new WadObjectTarget(session, moveableId), editor => Show(new SkeletonEditorWindowViewModel(editor, _tool, _configuration, this), _dialogs.Owner));
    }

    /// <inheritdoc/>
    public void ShowMeshEditor(IWadObjectId? focusObjectId)
    {
        if (_workspace.Destination is not { } session)
            return;

        Run(new WadTarget(session), editor => Show(new MeshEditorWindowViewModel(editor, _tool, _configuration, focusObjectId: focusObjectId), _dialogs.Owner));
    }

    /// <inheritdoc/>
    public WadMesh? EditMesh(EditorSession parent, WadMesh mesh, IWindowOwner owner)
        => ShowNestedMeshEditor(parent, owner, editor => new MeshEditorWindowViewModel(editor, _tool, _configuration, mesh));

    /// <inheritdoc/>
    public WadMesh? ChooseMesh(EditorSession parent, IWindowOwner owner)
        => ShowNestedMeshEditor(parent, owner, editor => new MeshEditorWindowViewModel(editor, _tool, _configuration) { ShowEditingTools = false });

    /// <summary>Runs an editor that commits into its wad: an accepted editor reports the change of the wad once its session ended.</summary>
    /// <param name="target">What the editor works on.</param>
    /// <param name="show">Shows the window of the editor in its session and returns whether the user accepted it.</param>
    /// <returns>Whether the user accepted the editor.</returns>
    internal static bool Edit(EditorTarget target, Func<EditorSession, bool> show)
    {
        bool accepted = Run(target, show);

        if (accepted)
            target.Document.NotifyChanged();

        return accepted;
    }

    /// <summary>Opens the editor session of a target, runs the editor in it and ends the session when the editor returns or throws.</summary>
    /// <typeparam name="TResult">What the editor returns.</typeparam>
    /// <param name="target">What the editor works on.</param>
    /// <param name="show">Shows the window of the editor in its session.</param>
    /// <returns>What the editor returned.</returns>
    internal static TResult Run<TResult>(EditorTarget target, Func<EditorSession, TResult> show)
    {
        using EditorSession editor = WadEditorSessions.Of(target.Session).Open(target);

        return show(editor);
    }

    private WadMesh? ShowNestedMeshEditor(EditorSession parent, IWindowOwner owner, Func<EditorSession, MeshEditorWindowViewModel> create)
    {
        return Run(new ParentEditorTarget(parent), editor =>
        {
            MeshEditorWindowViewModel viewModel = create(editor);

            return Show(viewModel, owner) ? viewModel.SelectedMesh : null;
        });
    }

    // The result that an editor records when it closes, which can differ from the button that closed it (a close box that the user answers with Yes saves).
    private bool Show(DialogViewModel viewModel, IWindowOwner owner)
    {
        _ = _host.ShowModal(viewModel, owner);

        return viewModel.DialogResult == true;
    }
}
