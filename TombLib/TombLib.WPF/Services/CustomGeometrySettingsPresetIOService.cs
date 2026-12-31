#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TombLib.GeometryIO;
using TombLib.Services.Abstract;
using TombLib.Utils;

namespace TombLib.Services;

/// <summary>
/// Service for loading and saving custom geometry settings presets to and from XML files.
/// </summary>
public sealed class CustomGeometrySettingsPresetIOService : ICustomGeometrySettingsPresetIOService
{
    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    /// <inheritdoc />
    public GeometryPresetsLoadResult LoadPresets(string filePath)
    {
        if (!File.Exists(filePath))
            return new([]);

        byte[] bytes;

        try
        {
            bytes = File.ReadAllBytes(filePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Warn(exception, "The preset file {0} cannot be read now; it is left as it is.", filePath);
            return new([], IsUnavailable: true);
        }

        try
        {
            using var stream = new MemoryStream(bytes);

            return new(XmlUtils.ReadXmlFile<List<IOGeometrySettingsPreset>>(stream));
        }
        catch (InvalidOperationException exception)
        {
            s_logger.Warn(exception, "The preset file {0} is damaged; it is set aside.", filePath);
            return SetAside(filePath);
        }
    }

    private static GeometryPresetsLoadResult SetAside(string filePath)
    {
        try
        {
            return new([], SetAsideAs: UnreadableFile.SetAside(filePath));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            s_logger.Warn(exception, "The damaged preset file {0} could not be set aside; it is left as it is.", filePath);
            return new([], IsUnavailable: true);
        }
    }

    /// <inheritdoc />
    public bool SavePresets(string filePath, IEnumerable<IOGeometrySettingsPreset> presets)
    {
        try
        {
            string? directoryName = Path.GetDirectoryName(filePath);

            if (directoryName is not null && !Directory.Exists(directoryName))
                Directory.CreateDirectory(directoryName);

            XmlUtils.WriteXmlFile(filePath, presets.ToList());
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            s_logger.Error(exception, "The presets could not be saved to {0}.", filePath);
            return false;
        }
    }
}
