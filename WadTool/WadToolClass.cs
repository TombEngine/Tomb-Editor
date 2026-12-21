#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Threading;
using TombLib;
using TombLib.Graphics;
using TombLib.LevelData;
using TombLib.Types;
using TombLib.Wad;
using WadTool.Documents;
using WadTool.Services;
using WadTool.Sessions;

namespace WadTool
{
    public interface IEditorEvent { }

    public enum SoundPreviewType
    {
        Land,
        LandWithMaterial,
        Water,
        Quicksand,
        Underwater
    }

    public enum MeshEditingMode
    {
        None,
        FaceAttributes,
        VertexRemap,
        VertexColorsAndNormals,
        VertexEffects,
        VertexWeights,
        Sphere
    }

    public class WadToolClass
    {
        // The editor event
        public event Action<IEditorEvent> EditorEventRaised;

        public void RaiseEvent(IEditorEvent eventObj)
        {
            SynchronizationContext.Current.Send(eventObj_ => EditorEventRaised?.Invoke((IEditorEvent)eventObj_), eventObj);
        }

        // The state of the open wads lives in the workspace and in the services of each wad session, and the reference level in its service; these members forward to them. A role
        // without a wad reads null. The two events of the hub that the editors still follow are raised from the messages of those services.
        private readonly IWadWorkspace _workspace;
        private readonly IReferenceLevelService _referenceLevel;
        private readonly IWadDocument _document;

        public Wad2 DestinationWad
        {
            get => _workspace.Destination?.Wad;
            set => ReplaceWad(WadArea.Destination, value);
        }

        public Wad2 SourceWad
        {
            get => _workspace.Source?.Wad;
            set => ReplaceWad(WadArea.Source, value);
        }

        // A destination that another wad replaces is marked unsaved, as a change of the destination is; the callers that load a file clear the mark after.
        private void ReplaceWad(WadArea area, Wad2? wad)
        {
            if (_workspace.Get(area)?.Wad == wad)
                return;

            if (wad is null)
            {
                _workspace.Close(area);
                return;
            }

            WadSession session = _workspace.Open(area, wad);

            if (area == WadArea.Destination)
                WadDocumentState.Of(session).MarkUnsaved();
        }

        // Loaded and unloaded through the reference level service only, which remembers the project for the next start.
        public Level? ReferenceLevel
            => _referenceLevel.Level;

        public Wad2 GetWad(WadArea? wadArea)
        {
            if (!wadArea.HasValue)
                return null;
            switch (wadArea.Value)
            {
                case WadArea.Source: return SourceWad;
                case WadArea.Destination: return DestinationWad;
                default: throw new ArgumentOutOfRangeException();
            }
        }

        // Raised when the destination wad changed or another wad (or none) became the destination.
        public class DestinationWadChangedEvent : IEditorEvent { }

        public void WadChanged(WadArea wadArea)
        {
            if (_workspace.Get(wadArea) is { } session)
                WadDocumentState.Of(session).NotifyChanged();
        }

        // Selection
        public MainSelection? MainSelection
        {
            get => _workspace.MainSelection;
            set => _workspace.MainSelection = value;
        }

        public class ReferenceLevelChangedEvent : IEditorEvent
        { }

        public class StaticSelectedLightChangedEvent : IEditorEvent
        { }
        public void StaticSelectedLightChanged()
        {
            RaiseEvent(new StaticSelectedLightChangedEvent());
        }

        public class StaticLightsChangedEvent : IEditorEvent
        { }
        public void StaticLightsChanged()
        {
            RaiseEvent(new StaticLightsChangedEvent());
        }

        public class BoneOffsetMovedEvent : IEditorEvent
        { }
        public void BoneOffsetMoved()
        {
            RaiseEvent(new BoneOffsetMovedEvent());
        }

        public class BonePickedEvent : IEditorEvent
        { }
        public void BonePicked()
        {
            RaiseEvent(new BonePickedEvent());
        }

        public class AnimationEditorMeshSelectedEvent : IEditorEvent
        {
            public AnimationMesh? Mesh { get; set; }
            public AnimationPose Model { get; set; }
            public AnimationEditorMeshSelectedEvent(AnimationPose model, AnimationMesh? mesh)
            {
                Model = model;
                Mesh = mesh;
            }
        }
        public void AnimationEditorMeshSelected(AnimationPose model, AnimationMesh? mesh)
        {
            RaiseEvent(new AnimationEditorMeshSelectedEvent(model, mesh));
        }

        public class AnimationEditorGizmoPickedEvent : IEditorEvent
        {
            public AnimationEditorGizmoPickedEvent() { }
        }
        public void AnimationEditorGizmoPicked()
        {
            RaiseEvent(new AnimationEditorGizmoPickedEvent());
        }

        public class AnimationEditorAnimationChangedEvent : IEditorEvent
        {
            public AnimationNode Animation { get; set; }
            public bool Focus { get; set; }

            public AnimationEditorAnimationChangedEvent(AnimationNode anim, bool focus)
            {
                Animation = anim;
                Focus = focus;
            }
        }
        public void AnimationEditorAnimationChanged(AnimationNode anim, bool focus)
        {
            RaiseEvent(new AnimationEditorAnimationChangedEvent(anim, focus));
        }

        public class AnimationEditorCurrentAnimationChangedEvent : IEditorEvent
        {
            public AnimationNode? Previous { get; set; }
            public AnimationNode Current  { get; set; }

            public AnimationEditorCurrentAnimationChangedEvent(AnimationNode? prev, AnimationNode curr)
            {
                Previous = prev;
                Current  = curr;
            }
        }
        public void AnimationEditorCurrentAnimationChanged(AnimationNode? prev, AnimationNode curr)
        {
            RaiseEvent(new AnimationEditorCurrentAnimationChangedEvent(prev, curr));
        }

        // Animation editor animcommand changed
        public class AnimationEditorAnimcommandChangedEvent : IEditorEvent
        { }
        public void AnimationEditorAnimcommandChanged()
        {
            RaiseEvent(new AnimationEditorAnimcommandChangedEvent());
        }

        // Animation editor state change
        public class AnimationEditorStateChangeEvent : IEditorEvent
        {
            public int NextAnimation { get; internal set; }
            public int NextFrame { get; internal set; }
            public VectorInt2 FrameRange { get; internal set; }
            public int BlendFrames { get; internal set; }
            public BezierCurve2 BlendCurve { get; internal set; }
        }
        public void ChangeState(int nextAnim, int nextFrame, int frameLow, int frameHigh, int blendFrames = 0, BezierCurve2 blendCurve = null)
        {
            RaiseEvent(new AnimationEditorStateChangeEvent
            {
                NextAnimation = nextAnim,
                NextFrame = nextFrame,
                FrameRange = new VectorInt2(frameLow, frameHigh),
                BlendFrames = blendFrames,
                BlendCurve = blendCurve
            });
        }

        // Animation editor playback toggle
        public class AnimationEditorPlaybackEvent : IEditorEvent
        {
            public bool Playing { get; set; }
            public bool Chained { get; set; }
        }
        public void TogglePlayback(bool playing, bool chained)
        {
            RaiseEvent(new AnimationEditorPlaybackEvent { Playing = playing, Chained = chained });
        }

        // Mesh editor element change
        public class MeshEditorElementChangedEvent : IEditorEvent
        {
            public int ElementIndex { get; set; }
        }
        public void MeshEditorElementChanged(int number)
        {
            RaiseEvent(new MeshEditorElementChangedEvent() { ElementIndex = number });
        }

        // The unsaved mark of the destination wad; false when no destination is open.
        public bool HasUnsavedChanges
            => _document.HasUnsavedChanges;

        public void ToggleUnsavedChanges(bool unsaved = true)
        {
            if (_workspace.Destination is not { } destination)
                return;

            var state = WadDocumentState.Of(destination);

            if (unsaved)
                state.MarkUnsaved();
            else
                state.MarkSaved();
        }

        // Undo-redo manager
        public WadToolUndoManager UndoManager { get; private set; }

        public class UndoStackChangedEvent : IEditorEvent
        {
            public bool UndoPossible { get; set; }
            public bool RedoPossible { get; set; }
            public bool UndoReversible { get; set; }
            public bool RedoReversible { get; set; }
        }
        public void UndoStackChanged()
        {
            RaiseEvent(new UndoStackChangedEvent()
            {
                UndoPossible = UndoManager.UndoPossible,
                RedoPossible = UndoManager.RedoPossible,
                UndoReversible = UndoManager.UndoReversible,
                RedoReversible = UndoManager.UndoReversible
            });
        }

        // The configuration gives the depth of the undo stack of the editors.
        public WadToolClass(Configuration configuration, IWadWorkspace workspace, IReferenceLevelService referenceLevel, IWadDocument document, IMessenger messenger)
        {
            _workspace = workspace;
            _referenceLevel = referenceLevel;
            _document = document;
            UndoManager = new WadToolUndoManager(this, configuration.AnimationEditor_UndoDepth);

            // The messages are sent on the UI thread, where the editors run, so the events are raised at once.
            messenger.Register<WadToolClass, WadSessionChangedMessage>(this, static (tool, message) =>
            {
                if (message.Area == WadArea.Destination)
                    tool.EditorEventRaised?.Invoke(new DestinationWadChangedEvent());
            });
            messenger.Register<WadToolClass, WadChangedMessage>(this, static (tool, message) =>
            {
                if (message.Session == tool._workspace.Destination)
                    tool.EditorEventRaised?.Invoke(new DestinationWadChangedEvent());
            });
            messenger.Register<WadToolClass, ReferenceLevelChangedMessage>(this, static (tool, _) => tool.EditorEventRaised?.Invoke(new ReferenceLevelChangedEvent()));
        }
    }
}
