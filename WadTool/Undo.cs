#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Generic;
using System.Linq;
using TombLib.Graphics;
using TombLib.Utils;
using TombLib.Wad;
using WadTool.Controls;
using WadTool.Editors;
using WadTool.Sessions;

namespace WadTool
{
    public abstract class AnimationEditorUndoRedoInstance : UndoRedoInstance
    {
        public AnimationEditor Parent { get; internal set; }
        protected int AnimCount;

        protected AnimationEditorUndoRedoInstance(AnimationEditor parent) { Parent = parent; AnimCount = Parent.Animations.Count; }
    }

    public class AnimationUndoInstance : AnimationEditorUndoRedoInstance
    {
        private AnimationNode Animation;

        public AnimationUndoInstance(AnimationEditor parent, AnimationNode anim) : base(parent)
        {
            Animation = anim.Clone();

            Valid = () => Parent.Animations.Count == AnimCount &&
                          Animation.DirectXAnimation is not null &&
                          Animation.WadAnimation is not null &&
                          Animation.Index >= 0 &&
                          Animation.Index < Parent.Animations.Count;

            UndoAction = () =>
            {
                Parent.Animations[Animation.Index] = Animation;
                Parent.AnimationChanged(Animation, true);
            };

            RedoInstance = () => new AnimationUndoInstance(Parent, Parent.Animations[Animation.Index]);
        }
    }

    public class MeshUndoInstance : UndoRedoInstance
    {
        private WadMesh Mesh;
        private PanelRenderingMesh Parent;

        public MeshUndoInstance(PanelRenderingMesh parent, WadMesh mesh)
        {
            Mesh = mesh.Clone();
            Parent = parent;

            Valid = () => Parent.Mesh is not null;
            UndoAction = () =>
            {
                Parent.ResetCameraOnMeshChange = false;
                Parent.Mesh = Mesh;
                Parent.ResetCameraOnMeshChange = true;
            };
            RedoInstance = () => new MeshUndoInstance(Parent, Parent.Mesh);
        }
    }

    /// <summary>
    /// The undo stack of one editor (the animation editor and the mesh editor push to theirs), a service of its editor session: it ends with the editor, so accepting or closing an
    /// editor drops its steps, and no editor reaches the steps of another. Every change of the stack is announced on the messenger of the editor.
    /// </summary>
    public class WadToolUndoManager : UndoManager
    {
        /// <summary>Initializes a new instance of the <see cref="WadToolUndoManager"/> class.</summary>
        /// <param name="editorMessenger">The messenger of the editor session, on which <see cref="UndoStackChangedMessage"/> is sent.</param>
        /// <param name="configuration">The configuration, which gives the number of steps that the stack keeps.</param>
        public WadToolUndoManager(IMessenger editorMessenger, Configuration configuration) : base(configuration.AnimationEditor_UndoDepth)
            => UndoStackChanged += (_, _) => editorMessenger.Send(new UndoStackChangedMessage(UndoPossible, RedoPossible));

        /// <summary>Gets the undo stack of an editor session.</summary>
        /// <param name="session">The editor session.</param>
        /// <returns>The stack, which the session makes at the first call.</returns>
        public static WadToolUndoManager Of(EditorSession session)
            => session.Services.GetRequiredService<WadToolUndoManager>();

        public void PushAnimationChanged(AnimationEditor editor, AnimationNode anim) => Push(new AnimationUndoInstance(editor, anim));
        public void PushAnimationChanged(AnimationEditor editor, List<AnimationNode> anims) => Push(anims.Select(anim => (new AnimationUndoInstance(editor, anim)) as UndoRedoInstance).ToList());
        public void PushMeshChanged(PanelRenderingMesh editor) => Push(new MeshUndoInstance(editor, editor.Mesh));
    }
}
