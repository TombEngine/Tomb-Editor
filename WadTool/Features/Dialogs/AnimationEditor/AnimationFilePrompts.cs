#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.GeometryIO;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.AnimationFiles;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Features.Pickers;
using WadTool.Notifications;
using WadTool.Operations;

namespace WadTool.Features.Dialogs.AnimEditor;

/// <summary>
/// The imports of the animation editor that ask or report: an XML file of the editor, whose failure is told to the user, and a model file, whose settings and animation the user
/// chooses. The cores are in <see cref="WadAnimationFiles"/>.
/// </summary>
internal static class AnimationFilePrompts
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>Reads the animation of an XML file of the editor, and tells the user when it cannot.</summary>
    /// <param name="notifications">The notifications of the editor.</param>
    /// <param name="fileName">The file.</param>
    /// <returns>The animation, or <see langword="null"/> when the file could not be read.</returns>
    public static WadAnimation? ImportXml(INotificationService notifications, string fileName)
    {
        try
        {
            return WadAnimationFiles.ReadXml(fileName);
        }
        catch (Exception exc)
        {
            notifications.Notify("Unknown error while importing animation! Possible reason: not valid XML format.", PopupType.Error);
            s_logger.Warn(exc, "Reading the animation of '" + fileName + "' failed.");
            return null;
        }
    }

    /// <summary>Asks for the settings of the 3D importer and, when the file has several animations, for the one to import, and reads it.</summary>
    /// <param name="configuration">The configuration, which remembers the animation preset that was used last.</param>
    /// <param name="notifications">The notifications of the editor, which tell why nothing was imported.</param>
    /// <param name="owner">The owner of the dialogs.</param>
    /// <param name="nodeCount">The number of bones of the moveable, which the animation must have.</param>
    /// <param name="fileName">The model file.</param>
    /// <returns>The animation, or <see langword="null"/> when the user canceled or the file has no animation that fits the moveable.</returns>
    public static WadAnimation? ImportFromModel(Configuration configuration, INotificationService notifications, IWindowOwner owner, int nodeCount, string fileName)
    {
        IReadOnlyList<IOAnimation> animations;

        // Import the model
        try
        {
            var chosen = GeometrySettingsPrompt.Ask(
                IOSettingsPresets.AnimationSettingsPresets,
                new() { ProcessAnimations = true, ProcessGeometry = false },
                WadMeshFiles.GetDefaultAnimationPreset(fileName, configuration.GeometryIO_LastUsedAnimationPresetName),
                owner);

            if (chosen is null)
                return null;

            configuration.GeometryIO_LastUsedAnimationPresetName = chosen.Preset;

            // We don't support animation importing from custom-written mqo importer yet...
            if (WadAnimationFiles.ReadModelAnimations(fileName, chosen.Settings) is not { } read)
            {
                notifications.Notify("Metasequoia importer isn't currently supported.", PopupType.Error);
                return null;
            }

            // If no animations, return null
            if (read.Count == 0)
            {
                notifications.Notify("Selected file has no supported animations!", PopupType.Error);
                return null;
            }

            animations = read;
        }
        catch (Exception ex)
        {
            notifications.Notify("Unknown error while importing animation. \n" + ex.Message, PopupType.Error);
            s_logger.Warn(ex, "Importing an animation from '" + fileName + "' failed.");
            return null;
        }

        IOAnimation? animToImport;

        if (animations.Count > 1)
        {
            int? index = ComboPickerBox.Show(owner, "Import animation", "Select animation to import:", animations.Select(o => o.Name).ToList());

            if (index is null)
                return null;

            animToImport = animations[index.Value];
        }
        else
        {
            animToImport = animations[0];
        }

        // Integrity check, for cases when something totally went wrong with assimp
        if (animToImport is null)
        {
            notifications.Notify("Animation importer encountered serious error. No animation imported.", PopupType.Error);
            return null;
        }

        // Integrity check, is there any valid frames?
        if (animToImport.Frames.Count <= 0)
        {
            notifications.Notify("Selected animation has no frames!", PopupType.Error);
            return null;
        }

        // Integrity check, number of bones = number of nodes?
        if (animToImport.NumNodes != nodeCount)
        {
            notifications.Notify("Selected animation has different number of bones!", PopupType.Error);
            return null;
        }

        return AnimationFile.FromModel(animToImport);
    }
}
