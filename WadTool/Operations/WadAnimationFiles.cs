#nullable enable

using Nickelony.Toolkit.Commands;
using NLog;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Serialization;
using TombLib.GeometryIO;
using TombLib.GeometryIO.Importers;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.AnimationFiles;
using TombLib.Workbench.AgentBridge;

namespace WadTool.Operations;

/// <summary>
/// Reads the animation files that the animation editor imports, without the file dialog, the settings window and the picker of the animation: the core of the animation import commands.
/// </summary>
internal static class WadAnimationFiles
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <summary>Reads the animations of a file.</summary>
    /// <param name="path">The file.</param>
    /// <param name="preset">The animation preset of the 3D importer for a model file, or <see langword="null"/> for the default.</param>
    /// <param name="lastUsedPreset">The name of the animation preset that the user used last.</param>
    /// <param name="index">The index that the imported animation will have in its moveable, which the next animations of a TRW file are relative to.</param>
    /// <returns>The animations of the file.</returns>
    /// <exception cref="CommandInvalidArgumentsException">The path is not a full path to a file that exists.</exception>
    /// <exception cref="ArgumentException">The format of the file or the preset is not valid.</exception>
    /// <exception cref="InvalidOperationException">The file could not be read, or it has no animation.</exception>
    public static AnimationFileContents Read(string? path, string? preset, string? lastUsedPreset, int index)
    {
        string fullPath = AgentFilePaths.RequireExistingFile(path, "animation file");
        var format = AnimationFile.GetFormat(fullPath);

        // The model files go through the 3D importer, which has the same limits as for meshes.
        if (format == AnimationFileFormat.Model)
            WadMeshFiles.RequireAnsiPath(fullPath);

        var settings = WadMeshFiles.GetAnimationSettings(preset, WadMeshFiles.GetDefaultAnimationPreset(fullPath, lastUsedPreset));

        try
        {
            return AnimationFile.Read(fullPath, settings, index);
        }
        catch (Exception exception) when (exception is not (OutOfMemoryException or ArgumentException))
        {
            throw new InvalidOperationException("The animation file could not be read: " + exception.Message, exception);
        }
    }

    /// <summary>Writes an animation to an XML file of the animation editor, replacing the file.</summary>
    /// <param name="animation">The animation.</param>
    /// <param name="fileName">The file.</param>
    /// <returns><see langword="false"/> when the file could not be written; the failure is logged.</returns>
    public static bool WriteXml(WadAnimation animation, string fileName)
    {
        try
        {
            // Serialize the animation to XML
            var xmlSerializer = new XmlSerializer(typeof(WadAnimation));
            string xml = "";

            using (var sww = new StringWriter())
            {
                using (var tw = new XmlTextWriter(sww))
                {
                    tw.Formatting = Formatting.Indented;
                    tw.Indentation = 4;

                    using (XmlWriter writer = XmlWriter.Create(tw))
                    {
                        xmlSerializer.Serialize(writer, animation);
                        xml = sww.ToString();
                    }
                }
            }

            // Write XML to file
            SafeFileWriter.Write(fileName, stream =>
            {
                using var writer = new StreamWriter(stream, leaveOpen: true);
                writer.Write(xml);
            });

            return true;
        }
        catch (Exception exc)
        {
            s_logger.Warn(exc, "Writing an animation to '" + fileName + "' failed.");
            return false;
        }
    }

    /// <summary>Gets the name of the file that a batch export writes an animation to, which <see cref="FindNumbered"/> finds again.</summary>
    /// <param name="index">The index of the animation in its moveable.</param>
    /// <param name="name">The name of the animation.</param>
    /// <returns>The index with four digits, the name without the characters that a file name cannot have, and the extension.</returns>
    public static string GetExportName(int index, string name)
        => index.ToString("D4", CultureInfo.InvariantCulture) + "_" + string.Concat(name.Select(static letter => letter < ' ' || "<>:\"/\\|?*".Contains(letter) ? '_' : letter)) + ".anim";

    /// <summary>Finds the animation files of a folder that a batch import reads: the XML files with a number in their name, which is the index of the animation that they replace.</summary>
    /// <param name="folder">The folder.</param>
    /// <returns>The files by index, and by name for one index.</returns>
    public static IReadOnlyList<(int Index, string File)> FindNumbered(string folder)
    {
        List<(int Index, string File)> files = [];

        foreach (string file in Directory.EnumerateFiles(folder).Where(static file => Path.GetExtension(file).Equals(".anim", StringComparison.OrdinalIgnoreCase)))
        {
            if (int.TryParse(Regex.Match(Path.GetFileName(file), @"[0-9]+").Value, CultureInfo.InvariantCulture, out int index))
                files.Add((index, file));
        }

        return [.. files.OrderBy(static file => file.Index).ThenBy(static file => file.File, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>Reads the animation of an XML file of the animation editor.</summary>
    /// <param name="fileName">The file.</param>
    /// <returns>The animation.</returns>
    /// <exception cref="Exception">The file could not be read, or it is not XML of an animation.</exception>
    public static WadAnimation ReadXml(string fileName)
    {
        using var reader = new StreamReader(fileName);
        return AnimationXmlReader.Read(reader);
    }

    /// <summary>Reads the animations of a model file with the 3D importer.</summary>
    /// <param name="fileName">The file, whose extension chooses the importer.</param>
    /// <param name="settings">The settings of the importer.</param>
    /// <returns>The animations of the file, or <see langword="null"/> when its importer is the one of Metasequoia, which reads no animations.</returns>
    /// <exception cref="Exception">The importer failed.</exception>
    public static IReadOnlyList<IOAnimation>? ReadModelAnimations(string fileName, IOGeometrySettings settings)
    {
        var importer = BaseGeometryImporter.CreateForFile(fileName, settings, null);
        var model = importer.ImportFromFile(fileName);

        return importer is MetasequoiaImporter ? null : ModelAxes.CorrectIfAsked(model.Animations, settings);
    }

    /// <summary>Reads the animation of a TRW file of WadMerger.</summary>
    /// <param name="fileName">The file.</param>
    /// <param name="sourceAnimIndex">The index that the animation will have in its moveable, which the next animations of the file are relative to.</param>
    /// <returns>The animation; state changes that could not be read are logged and left out.</returns>
    public static WadAnimation ReadTrw(string fileName, int sourceAnimIndex)
    {
        using var stream = File.OpenRead(fileName);
        var read = TrwAnimationReader.Read(stream, sourceAnimIndex);

        if (read.StateChangesDropped)
            s_logger.Warn(".trw file has incorrect state changes data block");

        return read.Animation;
    }
}
