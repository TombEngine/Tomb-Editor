#nullable enable

using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using TombLib.LevelData;
using TombLib.Services;
using TombLib.Utils;
using TombLib.WPF;
using TombLib.WPF.Services;

namespace TombEditor.LevelResources;

/// <summary>
/// Gives a wad, a texture, a sound catalog or a model another file. Other missing resources of the same kind that lie beside or near the new file are found too, and the user is asked once whether to take them all.
/// </summary>
/// <remarks>
/// The files are read in the background. For the level it is one undo step, pushed on the thread of the editor when all are replaced; undo is blocked until then, because an undo in the meantime would race with the
/// loading and be cleared by the late step. The settings of an open level settings window are a copy, which that window applies and undoes as a whole.
/// </remarks>
/// <param name="editor">The editor, which is told about the new resources.</param>
public sealed class ResourceReplacement(Editor editor)
{
    /// <summary>Asks the user for the new file and replaces it. The file that the resource has already is only read again when it could not be read before.</summary>
    /// <param name="owner">The window that owns the dialogs.</param>
    /// <param name="settings">The settings that hold the resource.</param>
    /// <param name="resource">The resource.</param>
    /// <param name="onCompleted">Runs when the files are read, not on the thread of the window; for a model on that thread, after each file.</param>
    public void Ask(IWindowOwner owner, LevelSettings settings, IReloadableResource resource, Action? onCompleted = null)
    {
        string? path = LevelFileDialog.BrowseFile(owner, settings, resource.GetPath(), "Select a new file for " + resource.ResourceType, resource.FileExtensions, VariableType.LevelDirectory, false);

        if (!string.IsNullOrEmpty(path) && (path != resource.GetPath() || resource.LoadException is not null))
            Replace(owner, settings, resource, path, onCompleted);
    }

    /// <summary>Replaces the file of a resource.</summary>
    /// <param name="owner">The window that owns the question.</param>
    /// <param name="settings">The settings that hold the resource.</param>
    /// <param name="resource">The resource.</param>
    /// <param name="path">The new file.</param>
    /// <param name="onCompleted">Runs when the files are read, not on the thread of the window; for a model on that thread, after each file.</param>
    /// <returns><see langword="false"/> when another change of the resources of the level is not finished yet.</returns>
    public bool Replace(IWindowOwner owner, LevelSettings settings, IReloadableResource resource, string path, Action? onCompleted = null)
    {
        bool isLevel = ReferenceEquals(settings, editor.Level.Settings);

        if (isLevel && !editor.EnsureNoResourceChangePending())
            return false;

        Dictionary<IReloadableResource, string> files = FindFiles(owner, settings, resource, path);
        ResourceChangeScope? undo = isLevel ? editor.BeginResourceChange(null, "Undo is blocked while the files of resources are being replaced.") : null;

        try
        {
            if (resource.ResourceType == ReloadableResourceType.ImportedGeometry)
                ReplaceOnThisThread(settings, files, onCompleted, undo);
            else
                ReplaceInBackground(settings, files, onCompleted, undo);
        }
        catch
        {
            undo?.Fail();
            throw;
        }

        return true;
    }

    private static Dictionary<IReloadableResource, string> FindFiles(IWindowOwner owner, LevelSettings settings, IReloadableResource resource, string path)
    {
        var files = new Dictionary<IReloadableResource, string> { { resource, path } };
        bool isAgreed = false;

        foreach (IReloadableResource other in resource.GetResourceList(settings).Where(other => other.LoadException is not null && !string.Equals(other.GetPath(), resource.GetPath())))
        {
            string found = PathC.TryFindFile(Path.GetDirectoryName(settings.MakeAbsolute(path)), settings.MakeAbsolute(other.GetPath()), 4, 4);

            if (!File.Exists(found))
                continue;

            if (!isAgreed && UserDialogs.Show(owner, $"Other missing {resource.ResourceType.ToString().SplitCamelcase().ToLower()} was found. Reconnect other resources?",
                "Reconnect offline media", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.No)
            {
                break;
            }

            isAgreed = true;
            files.TryAdd(other, settings.MakeRelative(found, VariableType.LevelDirectory));
        }

        return files;
    }

    // The loader of the models may lock up the graphics device or lose it when it runs beside the thread of the window.
    private void ReplaceOnThisThread(LevelSettings settings, Dictionary<IReloadableResource, string> files, Action? onCompleted, ResourceChangeScope? undo)
    {
        SynchronizationContext context = SynchronizationContext.Current ?? throw new InvalidOperationException("A model is replaced on the thread of a window.");

        foreach ((IReloadableResource resource, string path) in files)
        {
            context.Post(_ =>
            {
                Replace(settings, resource, path);
                onCompleted?.Invoke();
            }, null);
        }

        context.Post(_ => undo?.Dispose(), null);
    }

    private void ReplaceInBackground(LevelSettings settings, Dictionary<IReloadableResource, string> files, Action? onCompleted, ResourceChangeScope? undo)
        => Task.Run(() =>
        {
            foreach ((IReloadableResource resource, string path) in files)
                Replace(settings, resource, path);

            onCompleted?.Invoke();
        }).ContinueWith(_ => editor.SynchronizationContext.Post(_ => undo?.Dispose(), null));

    private void Replace(LevelSettings settings, IReloadableResource resource, string path)
    {
        editor.SendMessage("Reconnecting " + Path.GetFileName(path) + "...", PopupType.Info);
        resource.SetPath(settings, path);

        switch (resource.ResourceType)
        {
            case ReloadableResourceType.ImportedGeometry:
                editor.LoadedImportedGeometriesChange();
                break;

            case ReloadableResourceType.Texture:
                editor.LoadedTexturesChange();
                break;

            case ReloadableResourceType.Wad:
                editor.LoadedWadsChange();
                break;

            case ReloadableResourceType.SoundCatalog:
                editor.LoadedSoundsCatalogsChange();
                break;
        }
    }
}
