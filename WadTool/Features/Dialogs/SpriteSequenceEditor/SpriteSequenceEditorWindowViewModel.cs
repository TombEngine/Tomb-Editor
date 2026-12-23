#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Nickelony.Toolkit.MessageBox;
using NLog;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using WadTool.Documents;
using WadTool.Operations;
using WadTool.Sessions;

namespace WadTool.Features.Dialogs.SpriteSequenceEditor;

/// <summary>
/// Edits the sprites of a <see cref="WadSpriteSequence"/>
/// (add/remove/reorder/replace/export, alignment fields). All edits happen on a working copy;
/// on OK they are written back to <see cref="SpriteSequence"/> and the wad is marked unsaved.
/// The caller reports the change of the wad afterwards.
/// </summary>
public partial class SpriteSequenceEditorWindowViewModel : DialogViewModel
{
    private static readonly Logger logger = LogManager.GetCurrentClassLogger();

    private readonly WadDocumentState _document;
    private readonly ILocalizationService _localization;
    private string _currentPath;

    // Texture-keyed: each sprite texture is converted to a WPF bitmap only once.
    private readonly Cache<WadTexture, ImageSource> _imageCache = new(1024, texture => CreateImage(texture.Image));

    public WadSpriteSequence SpriteSequence { get; }
    public Wad2 Wad { get; }

    public ObservableCollection<SpriteRowViewModel> Sprites { get; } = new();

    public IReadOnlyList<WadSprite.HorizontalAlignment> HorizontalAlignments { get; } =
        (WadSprite.HorizontalAlignment[])Enum.GetValues(typeof(WadSprite.HorizontalAlignment));
    public IReadOnlyList<WadSprite.VerticalAlignment> VerticalAlignments { get; } =
        (WadSprite.VerticalAlignment[])Enum.GetValues(typeof(WadSprite.VerticalAlignment));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    [NotifyCanExecuteChangedFor(nameof(DeleteCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveUpCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveDownCommand))]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand))]
    [NotifyCanExecuteChangedFor(nameof(ReplaceSpriteCommand))]
    [NotifyCanExecuteChangedFor(nameof(RecalculateAlignmentCommand))]
    private SpriteRowViewModel? _selectedSprite;

    // Defaults: horizontal alignment Center, vertical alignment Bottom, scale 1.
    [ObservableProperty] private WadSprite.HorizontalAlignment _selectedHorizontalAlignment = WadSprite.HorizontalAlignment.Center;
    [ObservableProperty] private WadSprite.VerticalAlignment _selectedVerticalAlignment = WadSprite.VerticalAlignment.Bottom;
    [ObservableProperty] private double _scale = 1.0;

    public bool HasSelection => SelectedSprite is not null;

    /// <summary>Initializes a new instance of the <see cref="SpriteSequenceEditorWindowViewModel"/> class.</summary>
    /// <param name="target">The sprite sequence of a wad, whose wad is marked unsaved when the editor is accepted.</param>
    /// <param name="spriteSequence">The sprite sequence of the target.</param>
    /// <param name="localizationService">The language service, or <see langword="null"/> for the one of the program.</param>
    public SpriteSequenceEditorWindowViewModel(WadObjectTarget target, WadSpriteSequence spriteSequence,
        ILocalizationService? localizationService = null)
    {
        _localization = ServiceLocator.ResolveService(localizationService).WithKeysFor(this);

        SpriteSequence = spriteSequence;
        Wad = target.Wad;

        _document = target.Document;
        _currentPath = Wad.FileName;

        Title = string.Format(_localization["Title"], spriteSequence.Id.ToString(Wad.GameVersion));

        foreach (WadSprite sprite in spriteSequence.Sprites)
            Sprites.Add(new SpriteRowViewModel(sprite, Sprites.Count, GetImage));

        // Refresh initially: preselect the first sprite.
        if (Sprites.Count > 0)
            SelectedSprite = Sprites[0];
    }

    [RelayCommand]
    private void AddSprites()
    {
        List<WadSprite>? newSprites = AskForSpriteFiles();
        if (newSprites is null || newSprites.Count == 0)
            return;

        foreach (WadSprite sprite in newSprites)
            Sprites.Add(new SpriteRowViewModel(sprite, Sprites.Count, GetImage));

        // The last added row ends up selected and visible.
        SelectedSprite = Sprites[^1];
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Delete(IList? selectedItems)
    {
        foreach (SpriteRowViewModel row in RowsFrom(selectedItems))
            Sprites.Remove(row);

        Renumber();
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void MoveUp(IList? selectedItems)
    {
        // Multi-selection move up.
        List<int> indices = RowsFrom(selectedItems).Select(row => Sprites.IndexOf(row)).ToList();

        int lastItemIndex = 0;
        foreach (int index in indices)
        {
            if (index == lastItemIndex++)
                continue;

            Sprites.Move(index - 1, index);
        }

        Renumber();
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void MoveDown(IList? selectedItems)
    {
        // Multi-selection move down.
        List<int> indices = RowsFrom(selectedItems).Select(row => Sprites.IndexOf(row)).ToList();
        indices.Reverse();

        int lastItemIndex = Sprites.Count - 1;
        foreach (int index in indices)
        {
            if (index == lastItemIndex--)
                continue;

            Sprites.Move(index + 1, index);
        }

        Renumber();
    }

    /// <summary>Moves sprites to another place, as they are dragged. They keep their order and stand together afterwards.</summary>
    /// <param name="rows">The sprites.</param>
    /// <param name="index">The place in the list as it is now, which the sprites go before; the number of sprites for the end.</param>
    public void MoveTo(IReadOnlyCollection<SpriteRowViewModel> rows, int index)
    {
        List<SpriteRowViewModel> moved = [.. Sprites.Where(rows.Contains)];
        int target = Sprites.Take(index).Count(row => !moved.Contains(row));
        List<SpriteRowViewModel> order = [.. Sprites.Where(row => !moved.Contains(row))];
        order.InsertRange(target, moved);

        for (int i = 0; i < order.Count; i++)
        {
            if (!ReferenceEquals(Sprites[i], order[i]))
                Sprites.Move(Sprites.IndexOf(order[i]), i);
        }

        Renumber();
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void ReplaceSprite()
    {
        if (SelectedSprite is null)
            return;

        var fileDialog = new OpenFileDialog();
        fileDialog.Filter = ImageC.FileExtensions.GetFilter();
        fileDialog.Multiselect = false;
        ApplyCurrentPath(fileDialog);
        fileDialog.Title = _localization["ReplaceDialogTitle"];

        bool? dialogResult = fileDialog.ShowDialog(Owner);
        _currentPath = fileDialog.FileName;
        if (dialogResult != true)
            return;

        try
        {
            SelectedSprite.Replace(WadSpriteEdits.Load(fileDialog.FileName, SpriteAlignment.New));

            // The adjustment controls are reset after a replace.
            Scale = 1.0;
            SelectedHorizontalAlignment = WadSprite.HorizontalAlignment.Center;
            SelectedVerticalAlignment = WadSprite.VerticalAlignment.Bottom;
        }
        catch (Exception exc)
        {
            logger.Error(exc, "Unable to open file '" + fileDialog.FileName + "'.");
            UserDialogs.Show(Owner,
                string.Format(_localization["UnableToLoadSpriteMessage"], fileDialog.FileName, exc),
                _localization["UnableToLoadSpriteTitle"],
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Export(IList? selectedItems)
    {
        List<SpriteRowViewModel> rows = RowsFrom(selectedItems);
        if (rows.Count == 0)
            return;

        var fileDialog = new SaveFileDialog();
        fileDialog.Filter = ImageC.SaveFileFileExtensions.GetFilter(true);
        if (!string.IsNullOrWhiteSpace(_currentPath))
            try
            {
                fileDialog.InitialDirectory = Path.GetDirectoryName(_currentPath);
                fileDialog.FileName = "Untitled";
            }
            catch { }
        fileDialog.Title = _localization["ExportDialogTitle"];
        fileDialog.AddExtension = true;

        bool? dialogResult = fileDialog.ShowDialog(Owner);
        _currentPath = fileDialog.FileName;
        if (dialogResult != true)
            return;

        try
        {
            foreach (SpriteRowViewModel row in rows)
            {
                string fileName = fileDialog.FileName;
                if (rows.Count > 1)
                    fileName = Path.Combine(Path.GetDirectoryName(fileName)!,
                        Path.GetFileNameWithoutExtension(fileName) + Sprites.IndexOf(row).ToString("0000") + Path.GetExtension(fileName));
                row.Sprite.Texture.Image.SaveToFile(fileName);
            }
        }
        catch (Exception exc)
        {
            logger.Error(exc, "Unable to save file '" + fileDialog.FileName + "'.");
            UserDialogs.Show(Owner,
                string.Format(_localization["UnableToSaveSpriteMessage"], exc),
                _localization["UnableToSaveSpriteTitle"],
                MessageBoxIcon.Error);
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void RecalculateAlignment()
        => SelectedSprite?.Align(new SpriteAlignment(SelectedHorizontalAlignment, SelectedVerticalAlignment, (float)Scale));

    [RelayCommand]
    private void Confirm()
    {
        SaveChanges();
        RequestClose(true);
    }

    private void SaveChanges()
    {
        // Update data
        SpriteSequence.Sprites.Clear();
        SpriteSequence.Sprites.AddRange(Sprites.Select(row => row.Sprite));

        _document.MarkUnsaved();
    }

    [RelayCommand]
    private void Cancel()
    {
        // Like closing the window, cancel asks what to do with unsaved changes.
        if (CanClose())
            RequestClose(DialogResult == true);
    }

    /// <summary>Asks about unsaved changes, and returns false to keep the window open.</summary>
    public override bool CanClose()
    {
        if (DialogResult == true || Sprites.Select(row => row.Sprite).SequenceEqual(SpriteSequence.Sprites))
            return true;

        var answer = UserDialogs.Show(Owner, _localization["MsgUnsavedChanges"], "Confirm", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

        if (answer is not (MessageBoxOutcome.Yes or MessageBoxOutcome.No))
            return false;

        if (answer == MessageBoxOutcome.Yes)
            SaveChanges();

        RecordResult(answer == MessageBoxOutcome.Yes);

        return true;
    }

    /// <summary>Asks for the sprite files to add, including the retry/ignore/abort loop for files that cannot be loaded.</summary>
    private List<WadSprite>? AskForSpriteFiles()
    {
        var fileDialog = new OpenFileDialog();
        fileDialog.Filter = ImageC.FileExtensions.GetFilter();
        fileDialog.Multiselect = true;
        ApplyCurrentPath(fileDialog);
        fileDialog.Title = _localization["ImportDialogTitle"];

        bool? dialogResult = fileDialog.ShowDialog(Owner);
        _currentPath = fileDialog.FileName;
        if (dialogResult != true)
            return null;

        // Load sprites
        var sprites = new List<WadSprite>();
        foreach (string fileName in fileDialog.FileNames)
        {
            while (true)
            {
                try
                {
                    sprites.Add(WadSpriteEdits.Load(fileName, SpriteAlignment.New));
                    break;
                }
                catch (Exception exc)
                {
                    logger.Error(exc, "Unable to open file '" + fileName + "'.");
                    MessageBoxOutcome result = UserDialogs.Show(Owner,
                        string.Format(_localization["UnableToLoadSpriteMessage"], fileName, exc),
                        _localization["UnableToLoadSpriteTitle"],
                        fileDialog.FileNames.Length == 1 ? MessageBoxButtons.RetryCancel : MessageBoxButtons.AbortRetryIgnore,
                        MessageBoxIcon.Error,
                        fileDialog.FileNames.Length == 1 ? MessageBoxDefaultButton.Button2 : MessageBoxDefaultButton.Button1);

                    if (result == MessageBoxOutcome.Ignore)
                        break; // Skip this file, keep the rest.
                    if (result == MessageBoxOutcome.Retry)
                        continue;

                    return null; // Cancel/Abort: nothing is added at all.
                }
            }
        }

        return sprites;
    }

    private void ApplyCurrentPath(OpenFileDialog fileDialog)
    {
        if (string.IsNullOrWhiteSpace(_currentPath))
            return;

        try
        {
            fileDialog.InitialDirectory = Path.GetDirectoryName(_currentPath);
            fileDialog.FileName = Path.GetFileName(_currentPath);
        }
        catch { }
    }

    /// <summary>
    /// Resolves the rows a command should act on: the grid's multi-selection if provided,
    /// otherwise the single selected row; always in grid order.
    /// </summary>
    private List<SpriteRowViewModel> RowsFrom(IList? selectedItems)
    {
        List<SpriteRowViewModel> rows = selectedItems?.OfType<SpriteRowViewModel>().ToList() ?? new List<SpriteRowViewModel>();

        if (rows.Count == 0 && SelectedSprite is not null)
            rows.Add(SelectedSprite);

        return rows.OrderBy(row => Sprites.IndexOf(row)).ToList();
    }

    private void Renumber()
    {
        for (int i = 0; i < Sprites.Count; i++)
            Sprites[i].Index = i;
    }

    private ImageSource GetImage(WadTexture texture) => _imageCache[texture];

    /// <summary>Same ImageC-to-frozen-bitmap conversion as TombLib.WPF (TextureMapBase, animated textures preview).</summary>
    private static ImageSource CreateImage(ImageC image)
    {
        var bitmap = new WriteableBitmap(image.Width, image.Height, 96, 96, PixelFormats.Bgra32, null);
        bitmap.WritePixels(new Int32Rect(0, 0, image.Width, image.Height), image.ToByteArray(), image.Width * 4, 0);
        bitmap.Freeze();
        return bitmap;
    }

    private static IWindowOwner Owner => WPFUtils.GetWindowOwner();
}
