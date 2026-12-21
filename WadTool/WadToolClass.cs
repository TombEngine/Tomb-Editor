#nullable enable

using CommunityToolkit.Mvvm.Messaging;
using System;
using TombLib.LevelData;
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
        // The hub event, which the animated textures follow
        public event Action<IEditorEvent> EditorEventRaised;

        // The state of the open wads lives in the workspace and in the services of each wad session, and the reference level in its service; these members forward to them. A role
        // without a wad reads null. The event of the hub that the animated textures still follow is raised from the messages of those services.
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

        public WadToolClass(IWadWorkspace workspace, IReferenceLevelService referenceLevel, IWadDocument document, IMessenger messenger)
        {
            _workspace = workspace;
            _referenceLevel = referenceLevel;
            _document = document;

            // The messages are sent on the UI thread, where the subscribers of the hub run, so the events are raised at once.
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
        }
    }
}
