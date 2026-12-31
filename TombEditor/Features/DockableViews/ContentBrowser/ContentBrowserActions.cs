#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombEditor.Commands.Objects;
using TombEditor.LevelResources;
using TombEditor.Picks;
using TombEditor.Sessions;
using TombLib.GeometryIO;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;

namespace TombEditor.Features.DockableViews.ContentBrowser;

/// <summary>What the content browser does with the open level: it finds the objects of an item, loads wads and models, and keeps the favorites.</summary>
/// <param name="session">The session of the level.</param>
/// <param name="picks">The items that the user chose.</param>
/// <param name="search">Shows the objects of an item.</param>
/// <param name="replacement">Gives a wad that could not be loaded another file.</param>
/// <param name="wads">Loads wads.</param>
/// <param name="models">Loads models.</param>
/// <param name="choices">Keeps the favorites.</param>
internal sealed class ContentBrowserActions(
    LevelSession session,
    IPickService picks,
    ObjectSelectionCommands search,
    ResourceReplacement replacement,
    LevelWadFiles wads,
    ImportedGeometryFiles models,
    LevelSettingsChoices choices)
{
    /// <summary>Shows the next object of an item. A moveable or a static is chosen first.</summary>
    /// <param name="item">The item.</param>
    public void Locate(IWadObject? item)
    {
        if (item is ImportedGeometry geometry)
        {
            search.LocateImportedGeometry(geometry);
        }
        else if (item is WadMoveable or WadStatic)
        {
            picks.ChooseItems([item]);
            search.LocateItem();
        }
    }

    /// <summary>Asks the user for a wad and loads it. When none is loaded and one could not be, the user is asked for the file of that one.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="hasLoadedWads">Whether the browser shows a wad.</param>
    public void AddWad(IWindowOwner owner, bool hasLoadedWads)
    {
        LevelSettings settings = session.Level.Settings;

        if (!hasLoadedWads && settings.Wads.FirstOrDefault(static wad => wad.LoadException is not null) is { } failed)
        {
            replacement.Ask(owner, settings, failed);
            return;
        }

        wads.Add(owner);
    }

    /// <summary>Loads the wads and the models among files.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="files">The files.</param>
    public void AddFiles(IWindowOwner owner, IReadOnlyCollection<string> files)
    {
        LevelSettings settings = session.Level.Settings;

        var wadFiles = files
            .Where(f => Wad2.FileExtensions.Matches(f))
            .Select(f => settings.MakeRelative(f, VariableType.LevelDirectory))
            .ToList();

        if (wadFiles.Count > 0)
            wads.Add(owner, wadFiles);

        foreach (var file in files.Where(f => BaseGeometryImporter.FileExtensions.Matches(f)))
            models.Add(owner, settings.MakeRelative(file, VariableType.LevelDirectory));
    }

    /// <summary>Adds an item to the favorites or removes it.</summary>
    /// <param name="key">The key of the item.</param>
    /// <param name="isFavorite">Whether the item is a favorite.</param>
    public void SetFavorite(string key, bool isFavorite)
        => choices.SetFavorite(key, isFavorite);
}
