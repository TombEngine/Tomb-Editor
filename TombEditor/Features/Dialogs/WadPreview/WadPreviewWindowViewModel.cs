#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using TombEditor.Events;
using TombEditor.Sessions;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.Workbench.Settings;

namespace TombEditor.Features.Dialogs.WadPreview;

/// <summary>
/// View-model for <see cref="WadPreviewWindow"/>: holds the previewed <see cref="Wad2"/>,
/// the currently selected wad object and the moveable skin-substitution logic deciding
/// which object the 3D panel should actually render.
/// </summary>
internal partial class WadPreviewWindowViewModel : ObservableObject
{
    private readonly LevelSession _session;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ObjectToRender))]
    private IWadObject? _selectedObject;

    public Wad2 Wad { get; }

    /// <summary>Gets the messages of the services, which the 3D preview follows.</summary>
    public ViewMessages Messages { get; }

    /// <summary>Gets the settings of the user, which the 3D preview draws with.</summary>
    public ISettings Settings { get; }

    /// <summary>
    /// The object the preview panel should render: for moveables, substitutes the
    /// game-version skin's meshes into the dummy meshes; all other objects pass through unchanged.
    /// </summary>
    public IWadObject? ObjectToRender
    {
        get
        {
            if (SelectedObject is not WadMoveable moveable)
                return SelectedObject;

            var skinId = new WadMoveableId(
                TrCatalog.GetMoveableSkin(_session.Level.Settings.GameVersion, moveable.Id.TypeId));
            var skin = _session.Level.Settings.WadTryGetMoveable(skinId);

            return skin != null && skin != moveable
                ? moveable.ReplaceDummyMeshes(skin)
                : moveable;
        }
    }

    public WadPreviewWindowViewModel(Wad2 wad, LevelSession session, ViewMessages messages, ISettings settings)
    {
        Wad = wad;
        _session = session;
        Messages = messages;
        Settings = settings;
    }

    /// <summary>Sets the selection from a wad-tree object id, or clears it for <see langword="null"/>.</summary>
    public void SelectObject(IWadObjectId? id)
        => SelectedObject = id == null ? null : Wad.TryGet(id);
}
