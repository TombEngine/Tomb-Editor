#nullable enable

using NLog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Serialization;
using TombLib.Utils;

namespace TombLib;

public abstract class ConfigurationBase
{
    public enum VariableType
    {
        EditorDirectory
    }

    private static readonly Logger logger = LogManager.GetCurrentClassLogger();

    public const string VariableBegin = "$(";
    public const string VariableEnd = ")";
    public static readonly char Dir = Path.DirectorySeparatorChar;

    private const string ConfigFileSuffix = "Configuration.xml";

    public abstract string ConfigName { get; }

    [XmlIgnore]
    public LogLevel Log_MinLevel { get; set; } = LogLevel.Debug;
    [XmlElement(nameof(Log_MinLevel))]
    public string Log_MinLevelSerialized
    {
        get { return Log_MinLevel.Name; }
        set { Log_MinLevel = LogLevel.FromString(value); }
    }
    public bool Log_WriteToFile { get; set; } = true;
    public int Log_ArchiveN { get; set; } = Logging.DefaultArchiveCount;

    public string GetVariable(VariableType variableType)
    {
        switch (variableType)
        {
            case VariableType.EditorDirectory:
                return Path.GetDirectoryName(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)) ?? AppContext.BaseDirectory;
            default:
                throw new ArgumentException();
        }
    }

    public string ParseVariables(string path, params VariableType[] excluded)
    {
        int startIndex = 0;
        do
        {
            // Find variable
            startIndex = path.IndexOf(VariableBegin, startIndex);
            if (startIndex == -1)
                break;
            int afterStartIndex = startIndex + VariableBegin.Length;
            int endIndex = path.IndexOf(VariableEnd, afterStartIndex);
            if (endIndex == -1)
                break;
            string variableName = path.Substring(afterStartIndex, endIndex - afterStartIndex);

            // Parse variable
            VariableType variableType;
            if (!Enum.TryParse(variableName, out variableType) ||
                excluded.Contains(variableType))
            {
                startIndex = endIndex + VariableEnd.Length;
                continue;
            }
            string variableContent = GetVariable(variableType);
            path = path.Remove(startIndex, endIndex + VariableEnd.Length - startIndex);
            path = path.Insert(startIndex, variableContent);
            startIndex += variableContent.Length;
        } while (true);

        return path;
    }

    /// <summary>
    /// Gets the folder name of the tool in the user data of the suite (<see cref="SuiteUserData.GetToolFolder"/>): the name of the configuration file
    /// without <c>Configuration.xml</c>, such as <c>TombEditor</c>.
    /// </summary>
    public virtual string ToolName
        => ConfigName.EndsWith(ConfigFileSuffix, StringComparison.OrdinalIgnoreCase) ? ConfigName[..^ConfigFileSuffix.Length] : Path.GetFileNameWithoutExtension(ConfigName);

    public string GetDefaultPath()
    {
        // The configuration lives in the user data of the suite, which an update of the install folder never replaces. The first start copies the
        // file of an old install: <install>\Configs since version 1.3, and <install> itself before (SuiteDataMigration).
        SuiteDataMigration.EnsureMigrated(ToolName);

        string folder = SuiteUserData.GetToolFolder(ToolName);

        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.Warn(exception, "The settings folder \"" + folder + "\" could not be created.");
        }

        return Path.Combine(folder, ConfigName);
    }

    public void Save(Stream stream)
        => XmlUtils.WriteXmlFile(stream, GetType(), this);

    public void Save(string path)
        => XmlUtils.WriteXmlFile(path, GetType(), this);

    public void Save()
        => Save(GetDefaultPath());

    public void SaveTry()
    {
        if (!string.IsNullOrEmpty(GetDefaultPath()))
        {
            try
            {
                Save();
            }
            catch (Exception exc)
            {
                logger.Info(exc, "Unable to save configuration to \"" + GetDefaultPath() + "\"");
            }
        }
    }

    public T Load<T>(Stream stream) where T : ConfigurationBase
        => XmlUtils.ReadXmlFile<T>(stream);

    public T Load<T>(string filePath) where T : ConfigurationBase
        => XmlUtils.ReadXmlFile<T>(filePath);

    public T Load<T>() where T : ConfigurationBase
        => Load<T>(GetDefaultPath());

    public T LoadOrUseDefault<T>(ICollection<LogEventInfo>? log = null) where T : ConfigurationBase, new()
    {
        string path = GetDefaultPath();
        if (!File.Exists(path))
        {
            log?.Add(new LogEventInfo(LogLevel.Info, logger.Name, null, "Unable to load configuration from \"" + path + "\"", null, new FileNotFoundException("File not found", path)));
            return new T();
        }

        try
        {
            return Load<T>();
        }
        catch (Exception exc)
        {
            log?.Add(new LogEventInfo(LogLevel.Info, logger.Name, null, "Unable to load configuration from \"" + path + "\"", null, exc));
            return new T();
        }
    }
}
