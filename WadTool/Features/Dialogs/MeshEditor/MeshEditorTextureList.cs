#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Win32;
using Nickelony.Toolkit.MessageBox;
using NLog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.MeshEditing;
using TombLib.WPF;
using TombLib.WPF.Services;
using WadTool.Services;

namespace WadTool.Features.Dialogs.MeshEditor;

/// <summary>
/// The texturing area of the mesh editor: the list of textures (those of the mesh or of the whole wad, and those the user loaded), the texture map, and the commands that add,
/// replace, delete, export, rotate and mirror a texture and open the material editor and the animated texture editor.
/// </summary>
public sealed partial class MeshEditorTextureList : ObservableObject
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private readonly MeshEditorContext _context;
    private readonly IMessenger _messenger;
    private readonly WadTool.Configuration _configuration;

    [ObservableProperty] private bool _allTextures;
    [ObservableProperty] private Texture? _selectedTexture;
    [ObservableProperty] private bool _materialEditorEnabled;
    [ObservableProperty] private bool _showTextureTools = true;
    [ObservableProperty] private bool _showAllTexturesButton = true;

    /// <summary>Initializes the texturing area of an editor.</summary>
    /// <param name="context">What the parts of the editor share.</param>
    /// <param name="messenger">The messenger of the program, on which the animated texture editor follows the wad.</param>
    /// <param name="configuration">The configuration, which places the material editor and animated texture editor windows.</param>
    internal MeshEditorTextureList(MeshEditorContext context, IMessenger messenger, WadTool.Configuration configuration)
    {
        _context = context;
        _messenger = messenger;
        _configuration = configuration;
    }

    /// <summary>Raised after a texture was replaced, in the mesh or in every mesh of the wad, and the list was filled again.</summary>
    public event Action? Replaced;

    /// <summary>Gets or sets a value indicating whether the editor edits the meshes of the whole wad, where a replaced texture reaches every mesh.</summary>
    internal bool TreeMode { get; set; }

    /// <summary>Gets the textures that the list offers.</summary>
    public ObservableCollection<Texture> Textures { get; } = new();

    /// <summary>Gets the textures that the user loaded, which the list keeps until the editor closes and the animated texture editor offers too.</summary>
    internal List<WadTexture> UserTextures { get; } = new();

    /// <summary>
    /// Fills the list again: the textures that the user loaded and those of the faces of the mesh, with those of the whole wad when <see cref="AllTextures"/> is on. A list of the
    /// whole wad that has as many textures as before is left as it is unless <paramref name="force"/> is set. The selection stays on its texture, or goes to the first.
    /// </summary>
    /// <param name="force">Whether a list of the whole wad is filled again even when its count did not change.</param>
    public void Repopulate(bool force = false)
    {
        if (_context.Panel is null || _context.TextureMap is not { } map)
            return;

        bool wholeWad = AllTextures;
        var mesh = _context.PanelWithMesh?.Mesh;

        if (mesh is null && !wholeWad)
        {
            Textures.Clear();
            return;
        }

        var list = MeshTextures.Collect(UserTextures, mesh, wholeWad ? _context.Wad : null);

        if (wholeWad && !force && Textures.Count == list.Count)
            return;

        Textures.Clear();

        foreach (var texture in list)
            Textures.Add(texture);

        if (list.Count == 0)
        {
            SelectedTexture = null;
        }
        else if (map.SelectedTexture == TextureArea.None || !list.Contains(map.SelectedTexture.Texture))
        {
            map.SelectedTexture = TextureArea.None;
            SelectedTexture = list[0];
        }
        else
        {
            SelectedTexture = list[list.IndexOf(map.SelectedTexture.Texture)];
        }
    }

    /// <summary>Fills the list again after an undo or a redo, unless there is no mesh or the mesh uses exactly the textures of the wad.</summary>
    public void RepopulateIfChanged()
    {
        if (_context.Panel?.Mesh is not { } mesh || MeshTextures.UsesTheTexturesOfTheWad(mesh, _context.Wad))
            return;

        Repopulate();
    }

    /// <summary>Shows a texture area on the map and selects its texture in the list when the list has it.</summary>
    /// <param name="area">The texture area.</param>
    public void Select(TextureArea area)
    {
        if (_context.TextureMap is not { } map)
            return;

        map.ShowTexture(area);

        if (area.Texture.IsAvailable && Textures.Contains(area.Texture))
            SelectedTexture = area.Texture;
    }

    /// <summary>
    /// Adds the images of the files to the texture list and selects the last one. An image that is already in the list
    /// is not added again: its entry is selected and the user is told which one it is.
    /// </summary>
    internal void AddTextureFiles(IEnumerable<string> paths, bool isExternal)
    {
        foreach (var path in paths)
        {
            var image = ImageC.FromFile(path);

            if (!CheckTextureSize(image))
                continue;

            image.ReplaceColor(new ColorC(255, 0, 255, 255), new ColorC(0, 0, 0, 0));

            var newTexture = new WadTexture(image);

            if (isExternal)
                newTexture.AbsolutePath = path;

            var existing = Textures.FirstOrDefault(texture => texture.Equals(newTexture));

            if (existing is not null)
            {
                SelectedTexture = existing;
                _context.Notifications.Notify("The image of " + Path.GetFileName(path) + " is already in the texture list as '" + existing + "'.\nThe existing texture was selected.", PopupType.Info);
                continue;
            }

            Textures.Add(newTexture);
            SelectedTexture = newTexture;
            UserTextures.Add(newTexture);
        }
    }

    partial void OnSelectedTextureChanged(Texture? value)
    {
        if (_context.TextureMap is null)
            return;

        _context.TextureMap.ResetVisibleTexture(value, true);
        MaterialEditorEnabled = value is not null && !string.IsNullOrEmpty(value.AbsolutePath);
    }

    partial void OnAllTexturesChanged(bool value)
        => Repopulate();

    private bool CheckTextureSize(ImageC image)
    {
        if (image.Width <= MeshTextures.MaxPictureSize && image.Height <= MeshTextures.MaxPictureSize)
            return true;

        UserDialogs.Show(_context.Owner, Path.GetFileName(image.FileName) + " is oversized. UV precision loss may occur.\nResize texture up to 2048px and repeat.",
            "Texture is oversized", MessageBoxIcon.Error);
        return false;
    }

    [RelayCommand]
    private void AddEmbeddedTexture()
        => AddTexture(false);

    [RelayCommand]
    private void AddExternalTexture()
        => AddTexture(true);

    [RelayCommand]
    private void ReplaceEmbeddedTexture()
        => ReplaceTexture(false);

    [RelayCommand]
    private void ReplaceExternalTexture()
        => ReplaceTexture(true);

    private void AddTexture(bool isExternal)
    {
        var paths = LevelFileDialog.BrowseFiles(_context.Owner, null, null, "Load texture file", ImageC.FileExtensions).ToList();

        if (paths.Count == 0)
            return;

        AddTextureFiles(paths, isExternal);
    }

    // Replaces the texture on the map: in the mesh (one undo step), or, in tree mode, in every mesh of the wad after a confirmation (one undo step too).
    private void ReplaceTexture(bool isExternal)
    {
        if (_context.Panel is not { } panel || _context.TextureMap is not { VisibleTexture: { IsUnavailable: false } visible } map)
        {
            _context.Notifications.Notify("Unable to replace texture.\nSelected texture is invalid.", PopupType.Error);
            return;
        }

        var path = LevelFileDialog.BrowseFile(_context.Owner, null, null, "Load texture file", ImageC.FileExtensions, null, false);

        if (string.IsNullOrEmpty(path))
            return;

        var image = ImageC.FromFile(path);

        if (!CheckTextureSize(image))
            return;

        image.ReplaceColor(new ColorC(255, 0, 255, 255), new ColorC(0, 0, 0, 0));

        if (!isExternal)
            image.FileName = string.Empty;

        var newTexture = new WadTexture(image) { AbsolutePath = image.FileName };

        if (!TreeMode)
        {
            _context.PushMeshChanged();
            MeshTextures.Replace(panel.Mesh, visible, newTexture);
            FollowReplacement(newTexture);
        }
        else
        {
            var check = MeshTextures.CheckReplacement(_context.Wad, visible, image.Width, image.Height);

            if (check == TextureReplacementCheck.TooSmall)
            {
                _context.Notifications.Notify("New texture is smaller than existing one.\nPlease specify another texture.", PopupType.Error);
                return;
            }

            if (check == TextureReplacementCheck.Used && UserDialogs.Show(_context.Owner, "Replacing current texture will affect all meshes using it.\nContinue?",
                "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != MessageBoxOutcome.Yes)
            {
                return;
            }

            ReplaceInAllMeshes(visible, newTexture);
        }
    }

    /// <summary>Replaces a texture in every mesh of the wad, as one undo step.</summary>
    /// <param name="texture">The texture that is replaced.</param>
    /// <param name="replacement">The texture that replaces it.</param>
    internal void ReplaceInAllMeshes(Texture texture, Texture replacement)
    {
        var uses = MeshTextures.FindUses(_context.Wad, texture);

        if (uses.Count > 0)
        {
            _context.Undo.Push(new TextureReplacementStep(uses, texture, replacement, ReplaceIn));
            _context.Changes.MarkEdited();
        }

        ReplaceIn(uses, replacement);
    }

    private void ReplaceIn(IReadOnlyList<(WadMesh Mesh, int[] Faces)> uses, Texture replacement)
    {
        MeshTextures.Replace(uses, replacement);
        FollowReplacement(replacement);
    }

    // Lists the textures again after a replacement, and shows the selected area on the texture that the faces have now.
    private void FollowReplacement(Texture newTexture)
    {
        if (_context.TextureMap is not { } map)
            return;

        Repopulate(true);
        Replaced?.Invoke();

        if (map.SelectedTexture == TextureArea.None)
            return;

        var newSelectedTexture = map.SelectedTexture;
        newSelectedTexture.Texture = newTexture;
        Select(newSelectedTexture);
    }

    [RelayCommand]
    private void DeleteTexture()
    {
        if (_context.Panel is not { } panel || _context.TextureMap is not { } map)
            return;

        if (panel.Mesh.Polys.Any(poly => poly.Texture.Texture == map.VisibleTexture))
        {
            _context.Notifications.Notify("Unable to remove selected texture because it's still used in mesh.", PopupType.Error);
            return;
        }

        if (_context.Wad.MeshTexturesUnique.Contains(map.VisibleTexture as WadTexture))
        {
            _context.Notifications.Notify("Unable to remove selected texture because it's still used in wad.", PopupType.Error);
            return;
        }

        if (map.VisibleTexture is WadTexture listed && Textures.Contains(listed))
        {
            UserTextures.Remove(listed);
            Textures.Remove(listed);
        }

        if (Textures.Count > 0)
            SelectedTexture = Textures[0];
    }

    [RelayCommand]
    private void ExportTexture()
    {
        if (_context.TextureMap?.VisibleTexture is not { IsUnavailable: false } visible)
        {
            _context.Notifications.Notify("Unable to save texture.\nSelected texture is invalid.", PopupType.Error);
            return;
        }

        var fileDialog = new SaveFileDialog
        {
            Filter = ImageC.SaveFileFileExtensions.GetFilter(true),
            Title = "Choose a texture file name",
            FileName = Path.GetFileNameWithoutExtension(visible.ToString()),
            AddExtension = true
        };

        if (fileDialog.ShowDialog(_context.Owner) != true || fileDialog.FileName is not { } fileName)
            return;

        try
        {
            visible.Image.SaveToFile(fileName);
        }
        catch (Exception exc)
        {
            s_logger.Error(exc, "Unable to save texture to '{Path}'.", fileName);
            _context.Notifications.Notify("Unable to save texture. Exception: \n" + exc, PopupType.Error);
        }
    }

    [RelayCommand]
    private void RotateTexture()
    {
        if (_context.TextureMap is not { VisibleTexture: { IsUnavailable: false } } map)
            return;

        var area = map.SelectedTexture;
        area.Rotate(1);
        map.SelectedTexture = area;
    }

    [RelayCommand]
    private void MirrorTexture()
    {
        if (_context.TextureMap is not { VisibleTexture: { IsUnavailable: false } } map)
            return;

        var area = map.SelectedTexture;
        area.Mirror();
        map.SelectedTexture = area;
    }

    [RelayCommand]
    private void MaterialEditor()
    {
        var texture = SelectedTexture as WadTexture;
        var list = Textures.Where(listed => !string.IsNullOrEmpty(listed.AbsolutePath));
        var result = MaterialEditorDialog.Show(list, new ConfigurationWindowPlacementStore(_configuration), texture);

        if (result.MaterialChanged)
            _context.Notifications.Notify("Material settings for current texture were saved to " + result.MaterialFileName + ".", PopupType.Info);
    }

    // Opens the animated texture editor on the wad of the editor, which offers the textures that the user loaded too. The mark is raised at once, whatever the outer editor does with
    // its own window afterwards.
    [RelayCommand]
    private void AnimationRanges()
        => AnimatedTextureChanges.Edit(_context.Session.Target.Session, _messenger, _configuration, UserTextures, _context.Owner);
}
